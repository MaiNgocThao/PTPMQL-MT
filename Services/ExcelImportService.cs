using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using DemoMVC1.Data;
using DemoMVC1.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DemoMVC1.Services;

public sealed record ImportTableOption(string Name, string Label, IReadOnlyList<string> Columns);

public sealed record ImportIssue(int Row, string? Column, string Message);

public sealed record ImportPreviewRow(int Row, IReadOnlyDictionary<string, string> Values);

public sealed record ExcelImportResult(
    string Table,
    string Mode,
    int TotalRecords,
    int ValidRecords,
    int InvalidRecords,
    int ImportedRecords,
    IReadOnlyList<ImportIssue> Errors,
    IReadOnlyList<ImportPreviewRow> PreviewRows,
    bool Success);

public sealed class ExcelImportService(ApplicationDbContext context)
{
    private const string AppendMode = "append";
    private const string OverwriteMode = "overwrite";
    private static readonly JsonSerializerOptions KeySerializerOptions = new()
    {
        PropertyNameCaseInsensitive = false
    };

    public IReadOnlyList<ImportTableOption> GetTables()
    {
        return GetImportableEntities()
            .Select(entity => new ImportTableOption(
                entity.GetTableName()!,
                entity.ClrType.Name,
                GetScalarProperties(entity).Select(property => property.Name).ToArray()))
            .ToArray();
    }

    public Task<ExcelImportResult> PreviewAsync(
        IFormFile file,
        string tableName,
        string mode,
        CancellationToken cancellationToken = default)
    {
        return PreviewResultAsync(file, tableName, mode, cancellationToken);
    }

    public async Task<ExcelImportResult> ImportAsync(
        IFormFile file,
        string tableName,
        string mode,
        CancellationToken cancellationToken = default)
    {
        ValidateMode(mode);
        var entityType = FindEntityType(tableName);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var analysis = await AnalyzeAsync(file, tableName, mode, cancellationToken);
            if ((mode == OverwriteMode && !analysis.Result.Success) ||
                analysis.Rows.All(row => row.Issues.Count > 0))
            {
                await transaction.RollbackAsync(cancellationToken);
                return analysis.Result;
            }

            var validRows = analysis.Rows.Where(row => row.Issues.Count == 0).ToArray();
            if (mode == AppendMode)
            {
                foreach (var row in validRows)
                {
                    context.Entry(row.Entity).State = EntityState.Added;
                }
            }
            else
            {
                await ReplaceRowsAsync(entityType, validRows, cancellationToken);
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return analysis.Result with { ImportedRecords = validRows.Length, Success = true };
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task<ExcelImportResult> PreviewResultAsync(
        IFormFile file,
        string tableName,
        string mode,
        CancellationToken cancellationToken)
    {
        return (await AnalyzeAsync(file, tableName, mode, cancellationToken)).Result;
    }

    private async Task<Analysis> AnalyzeAsync(
        IFormFile file,
        string tableName,
        string mode,
        CancellationToken cancellationToken)
    {
        ValidateMode(mode);
        var entityType = FindEntityType(tableName);
        ExcelWorksheet worksheet;
        try
        {
            worksheet = await ExcelWorkbookReader.ReadAsync(file, cancellationToken);
        }
        catch (InvalidDataException exception)
        {
            return new Analysis(Failure(tableName, mode, exception.Message), []);
        }
        catch (Exception exception) when (exception is InvalidOperationException or
                                           IOException or
                                           System.Xml.XmlException or
                                           OverflowException or
                                           ArgumentException)
        {
            return new Analysis(Failure(tableName, mode, $"Tệp Excel không hợp lệ: {exception.Message}"), []);
        }

        var issues = new List<ImportIssue>();
        var properties = GetScalarProperties(entityType);
        var propertyByName = properties.ToDictionary(property => property.Name, StringComparer.OrdinalIgnoreCase);
        var headers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in worksheet.Headers)
        {
            if (!headers.Add(header))
            {
                issues.Add(new ImportIssue(1, header, "Tên cột bị lặp."));
            }
            else if (!propertyByName.ContainsKey(header))
            {
                issues.Add(new ImportIssue(1, header, "Cột không tồn tại trong bảng được chọn."));
            }
        }

        var requiredProperties = GetRequiredProperties(entityType, properties);
        foreach (var required in requiredProperties.Where(required => !headers.Contains(required.Name)))
        {
            issues.Add(new ImportIssue(1, required.Name, "Thiếu cột bắt buộc."));
        }

        var incomingRows = new List<ValidatedRow>(worksheet.Rows.Count);
        foreach (var row in worksheet.Rows)
        {
            var rowIssues = new List<ImportIssue>();
            foreach (var issue in issues.Where(issue => issue.Row == 1))
            {
                rowIssues.Add(issue with { Row = row.Number });
            }

            var entity = Activator.CreateInstance(entityType.ClrType)
                ?? throw new InvalidOperationException($"Không thể khởi tạo kiểu {entityType.ClrType.Name}.");
            foreach (var header in worksheet.Headers)
            {
                if (!propertyByName.TryGetValue(header, out var property))
                {
                    continue;
                }

                var rawValue = row.Values.GetValueOrDefault(header, string.Empty);
                if (string.IsNullOrWhiteSpace(rawValue))
                {
                    if (!property.IsNullable)
                    {
                        rowIssues.Add(new ImportIssue(row.Number, property.Name, "Giá trị bắt buộc không được để trống."));
                    }
                    else
                    {
                        property.PropertyInfo!.SetValue(entity, null);
                    }

                    continue;
                }

                try
                {
                    var value = ConvertValue(rawValue, property.ClrType);
                    property.PropertyInfo!.SetValue(entity, value);
                }
                catch (Exception exception) when (exception is FormatException or OverflowException or ArgumentException)
                {
                    rowIssues.Add(new ImportIssue(
                        row.Number,
                        property.Name,
                        $"Giá trị '{rawValue}' không đúng kiểu {GetTypeLabel(property.ClrType)}."));
                }
            }

            var validationResults = new List<ValidationResult>();
            Validator.TryValidateObject(entity, new ValidationContext(entity), validationResults, validateAllProperties: true);
            foreach (var validation in validationResults)
            {
                var member = validation.MemberNames.FirstOrDefault();
                rowIssues.Add(new ImportIssue(
                    row.Number,
                    member,
                    validation.ErrorMessage ?? "Giá trị không hợp lệ."));
            }

            incomingRows.Add(new ValidatedRow(row.Number, entity, row.Values, rowIssues));
        }

        await ValidateIncomingDuplicatesAsync(entityType, incomingRows, mode, cancellationToken);
        await ValidateForeignKeysAsync(entityType, incomingRows, mode, issues, cancellationToken);
        await ValidateOverwriteReferencesAsync(entityType, incomingRows, mode, issues, cancellationToken);

        var combinedIssues = incomingRows.SelectMany(row => row.Issues).ToList();
        combinedIssues.AddRange(issues);
        var invalidRowNumbers = combinedIssues
            .Where(issue => issue.Row > 1)
            .Select(issue => issue.Row)
            .Distinct()
            .ToHashSet();
        var validRecords = incomingRows.Count(row => !invalidRowNumbers.Contains(row.Row));
        var totalRecords = incomingRows.Count;
        var allErrors = combinedIssues
            .Distinct()
            .Take(500)
            .ToArray();
        var succeeded = totalRecords > 0 && invalidRowNumbers.Count == 0 && issues.Count == 0;
        var result = new ExcelImportResult(
            tableName,
            mode,
            totalRecords,
            validRecords,
            totalRecords - validRecords,
            0,
            allErrors,
            incomingRows.Take(20)
                .Select(row => new ImportPreviewRow(row.Row, row.SourceValues))
                .ToArray(),
            succeeded);
        return new Analysis(result, incomingRows);
    }

    private async Task ReplaceRowsAsync(
        IEntityType entityType,
        IReadOnlyList<ValidatedRow> incomingRows,
        CancellationToken cancellationToken)
    {
        var entitySet = GetEntitySet(entityType);
        var existingRows = await entitySet.Cast<object>().ToListAsync(cancellationToken);
        var primaryKey = entityType.FindPrimaryKey()
            ?? throw new InvalidOperationException($"Bảng {entityType.GetTableName()} không có khóa chính.");
        var incomingByKey = incomingRows.ToDictionary(
            row => CreateKey(primaryKey.Properties, row.Entity),
            row => row.Entity);
        var existingByKey = existingRows.ToDictionary(
            row => CreateKey(primaryKey.Properties, row),
            row => row);

        foreach (var (key, existing) in existingByKey)
        {
            if (!incomingByKey.TryGetValue(key, out var replacement))
            {
                context.Entry(existing).State = EntityState.Deleted;
                continue;
            }

            foreach (var property in GetScalarProperties(entityType))
            {
                if (!primaryKey.Properties.Contains(property) && property.ValueGenerated == ValueGenerated.Never)
                {
                    property.PropertyInfo!.SetValue(existing, property.PropertyInfo.GetValue(replacement));
                }
            }
        }

        foreach (var (key, replacement) in incomingByKey)
        {
            if (!existingByKey.ContainsKey(key))
            {
                context.Entry(replacement).State = EntityState.Added;
            }
        }
    }

    private async Task ValidateIncomingDuplicatesAsync(
        IEntityType entityType,
        List<ValidatedRow> rows,
        string mode,
        CancellationToken cancellationToken)
    {
        var indexes = new List<IReadOnlyList<IProperty>>();
        var primaryKey = entityType.FindPrimaryKey();
        if (primaryKey is not null)
        {
            indexes.Add(primaryKey.Properties);
        }

        indexes.AddRange(entityType.GetIndexes().Where(index => index.IsUnique).Select(index => index.Properties));
        var existingRows = mode == AppendMode
            ? await LoadEntitiesAsync(entityType, cancellationToken)
            : [];
        foreach (var indexProperties in indexes)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var existing in existingRows)
            {
                AddUniqueKey(seen, indexProperties, existing);
            }

            foreach (var row in rows.Where(row => row.Issues.Count == 0))
            {
                if (HasNullValue(indexProperties, row.Entity))
                {
                    continue;
                }

                var key = CreateKey(indexProperties, row.Entity);
                if (!seen.Add(key))
                {
                    row.Issues.Add(new ImportIssue(
                        row.Row,
                        indexProperties[0].Name,
                        mode == AppendMode
                            ? "Bản ghi trùng khóa hoặc giá trị duy nhất đã tồn tại; không tự ý ghi đè."
                            : "Tệp có bản ghi trùng khóa hoặc giá trị duy nhất."));
                }
            }
        }
    }

    private async Task ValidateForeignKeysAsync(
        IEntityType entityType,
        List<ValidatedRow> rows,
        string mode,
        List<ImportIssue> issues,
        CancellationToken cancellationToken)
    {
        foreach (var foreignKey in entityType.GetForeignKeys())
        {
            var principalType = foreignKey.PrincipalEntityType;
            HashSet<string>? principalKeys = null;
            if (principalType.ClrType == entityType.ClrType && mode == OverwriteMode)
            {
                var primary = entityType.FindPrimaryKey()!;
                principalKeys = rows
                    .Where(row => row.Issues.Count == 0)
                    .Select(row => CreateKey(primary.Properties, row.Entity))
                    .ToHashSet(StringComparer.Ordinal);
            }
            else
            {
                var principalRows = await LoadEntitiesAsync(principalType, cancellationToken);
                principalKeys = principalRows
                    .Select(row => CreateKey(foreignKey.PrincipalKey.Properties, row))
                    .ToHashSet(StringComparer.Ordinal);
            }

            foreach (var row in rows.Where(row => row.Issues.Count == 0))
            {
                var values = foreignKey.Properties
                    .Select(property => property.PropertyInfo!.GetValue(row.Entity))
                    .ToArray();
                if (values.All(value => value is null) && foreignKey.Properties.All(property => property.IsNullable))
                {
                    continue;
                }

                var key = CreateKey(foreignKey.Properties, row.Entity);
                if (values.Any(value => value is null) || !principalKeys.Contains(key))
                {
                    row.Issues.Add(new ImportIssue(
                        row.Row,
                        foreignKey.Properties[0].Name,
                        $"Không tìm thấy bản ghi khóa ngoại tương ứng trong bảng {principalType.GetTableName()}."));
                }
            }
        }
    }

    private async Task ValidateOverwriteReferencesAsync(
        IEntityType entityType,
        List<ValidatedRow> rows,
        string mode,
        List<ImportIssue> issues,
        CancellationToken cancellationToken)
    {
        if (mode != OverwriteMode)
        {
            return;
        }

        foreach (var dependentForeignKey in context.Model.GetEntityTypes()
                     .SelectMany(dependent => dependent.GetForeignKeys()
                         .Where(foreignKey => foreignKey.PrincipalEntityType.ClrType == entityType.ClrType)))
        {
            var incomingKeys = rows
                .Where(row => row.Issues.Count == 0)
                .Select(row => CreateKey(dependentForeignKey.PrincipalKey.Properties, row.Entity))
                .ToHashSet(StringComparer.Ordinal);
            var dependentRows = await LoadEntitiesAsync(dependentForeignKey.DeclaringEntityType, cancellationToken);
            foreach (var dependent in dependentRows)
            {
                if (dependentForeignKey.Properties.Any(property => property.PropertyInfo!.GetValue(dependent) is null))
                {
                    continue;
                }

                var referencedKey = CreateKey(dependentForeignKey.Properties, dependent);
                if (!incomingKeys.Contains(referencedKey))
                {
                    issues.Add(new ImportIssue(
                        1,
                        dependentForeignKey.Properties[0].Name,
                        $"Không thể ghi đè: bảng {dependentForeignKey.DeclaringEntityType.GetTableName()} đang tham chiếu khóa sẽ bị xóa."));
                    return;
                }
            }
        }
    }

    private async Task<List<object>> LoadEntitiesAsync(IEntityType entityType, CancellationToken cancellationToken)
    {
        return await GetEntitySet(entityType)
            .Cast<object>()
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    private IQueryable GetEntitySet(IEntityType entityType)
    {
        var setMethod = typeof(DbContext).GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Single(method => method.Name == nameof(DbContext.Set) &&
                              method.IsGenericMethodDefinition &&
                              method.GetParameters().Length == 0);
        return (IQueryable)setMethod.MakeGenericMethod(entityType.ClrType).Invoke(context, null)!;
    }

    private static void AddUniqueKey(HashSet<string> keys, IReadOnlyList<IProperty> properties, object entity)
    {
        if (!HasNullValue(properties, entity))
        {
            keys.Add(CreateKey(properties, entity));
        }
    }

    private static bool HasNullValue(IReadOnlyList<IProperty> properties, object entity)
    {
        return properties.Any(property => property.PropertyInfo!.GetValue(entity) is null);
    }

    private static string CreateKey(IReadOnlyList<IProperty> properties, object entity)
    {
        var values = properties.Select(property => property.PropertyInfo!.GetValue(entity)).ToArray();
        return JsonSerializer.Serialize(values, KeySerializerOptions);
    }

    private static IReadOnlyList<IProperty> GetScalarProperties(IEntityType entityType)
    {
        return entityType.GetProperties()
            .Where(property => !property.IsShadowProperty() && property.PropertyInfo?.CanWrite == true)
            .ToArray();
    }

    private static IReadOnlyList<IProperty> GetRequiredProperties(
        IEntityType entityType,
        IReadOnlyList<IProperty> properties)
    {
        var required = new HashSet<IProperty>(entityType.FindPrimaryKey()?.Properties ?? []);
        foreach (var property in properties.Where(property => !property.IsNullable))
        {
            required.Add(property);
        }

        return required.ToArray();
    }

    private IEnumerable<IEntityType> GetImportableEntities()
    {
        var remaining = context.Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Namespace == typeof(Student).Namespace &&
                entity.GetTableName() is not null &&
                !IsIdentityTable(entity.GetTableName()!));
        var pending = remaining.ToHashSet();
        var ordered = new List<IEntityType>(pending.Count);
        while (pending.Count > 0)
        {
            var ready = pending
                .Where(entity => entity.GetForeignKeys().All(foreignKey =>
                    foreignKey.PrincipalEntityType.ClrType == entity.ClrType ||
                    !pending.Any(candidate => candidate.ClrType == foreignKey.PrincipalEntityType.ClrType)))
                .OrderBy(entity => entity.GetTableName(), StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (ready.Length == 0)
            {
                ready = pending.OrderBy(entity => entity.GetTableName(), StringComparer.OrdinalIgnoreCase).ToArray();
            }

            ordered.AddRange(ready);
            pending.ExceptWith(ready);
        }

        return ordered;
    }

    private IEntityType FindEntityType(string tableName)
    {
        return GetImportableEntities().FirstOrDefault(entity =>
                   string.Equals(entity.GetTableName(), tableName, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(entity.ClrType.Name, tableName, StringComparison.OrdinalIgnoreCase))
               ?? throw new ArgumentException("Bảng được chọn không hỗ trợ nhập dữ liệu.", nameof(tableName));
    }

    private static bool IsIdentityTable(string tableName)
    {
        return tableName.StartsWith("AspNet", StringComparison.OrdinalIgnoreCase) ||
               tableName.Equals("IdentityUser", StringComparison.OrdinalIgnoreCase) ||
               tableName.Equals("IdentityRole", StringComparison.OrdinalIgnoreCase);
    }

    private static object? ConvertValue(string value, Type destinationType)
    {
        var targetType = Nullable.GetUnderlyingType(destinationType) ?? destinationType;
        if (targetType == typeof(string))
        {
            return value;
        }

        if (targetType == typeof(DateTime) &&
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var dateSerial))
        {
            return DateTime.FromOADate(dateSerial);
        }

        if (targetType == typeof(DateTimeOffset))
        {
            return DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        }

        if (targetType == typeof(Guid))
        {
            return Guid.Parse(value);
        }

        if (targetType == typeof(double))
        {
            return double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        if (targetType == typeof(float))
        {
            return float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        if (targetType == typeof(decimal))
        {
            return decimal.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        if (targetType.IsEnum)
        {
            return Enum.Parse(targetType, value, ignoreCase: true);
        }

        return Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
    }

    private static string GetTypeLabel(Type type)
    {
        return (Nullable.GetUnderlyingType(type) ?? type).Name;
    }

    private static ExcelImportResult Failure(string tableName, string mode, string message)
    {
        return new ExcelImportResult(
            tableName,
            mode,
            0,
            0,
            0,
            0,
            [new ImportIssue(1, null, message)],
            [],
            false);
    }

    private static void ValidateMode(string mode)
    {
        if (mode is not AppendMode and not OverwriteMode)
        {
            throw new ArgumentException("Chế độ nhập phải là append hoặc overwrite.", nameof(mode));
        }
    }

    private sealed record ValidatedRow(
        int Row,
        object Entity,
        IReadOnlyDictionary<string, string> SourceValues,
        List<ImportIssue> Issues);

    private sealed record Analysis(ExcelImportResult Result, List<ValidatedRow> Rows);
}
