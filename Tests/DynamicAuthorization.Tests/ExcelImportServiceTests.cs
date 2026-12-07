using System.IO.Compression;
using System.Security;
using System.Text;
using DemoMVC1.Controllers;
using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DynamicAuthorization.Tests;

public class ExcelImportServiceTests
{
    [Fact]
    public async Task AppendImportsValidRowsAndSkipsExistingAndDuplicateRecords()
    {
        await using var database = await CreateDatabaseAsync();
        database.Context.Products.Add(new Product
        {
            MaSanPham = "EXISTING",
            TenSanPham = "Old",
            Gia = 10
        });
        await database.Context.SaveChangesAsync();
        var service = new ExcelImportService(database.Context);
        var upload = CreateWorkbook(
            ["MaSanPham", "TenSanPham", "Gia"],
            ["NEW", "New item", "20"],
            ["EXISTING", "Overwrite attempt", "99"],
            ["NEW", "Duplicate in file", "30"],
            ["BAD", "Invalid price", "1,50"]);

        var result = await service.ImportAsync(upload, "Product", "append");

        Assert.True(result.Success);
        Assert.Equal(4, result.TotalRecords);
        Assert.Equal(1, result.ImportedRecords);
        Assert.Equal(3, result.InvalidRecords);
        Assert.Contains(result.Errors, error => error.Row == 5 && error.Column == "Gia");
        Assert.Equal("Old", (await database.Context.Products.FindAsync("EXISTING"))!.TenSanPham);
        Assert.NotNull(await database.Context.Products.FindAsync("NEW"));
        Assert.Null(await database.Context.Products.FindAsync("BAD"));
    }

    [Fact]
    public async Task OverwriteReplacesOnlySelectedTable()
    {
        await using var database = await CreateDatabaseAsync();
        database.Context.Products.Add(new Product
        {
            MaSanPham = "OLD",
            TenSanPham = "Old item",
            Gia = 10
        });
        await database.Context.SaveChangesAsync();
        var facultyCount = await database.Context.Faculties.CountAsync();
        var service = new ExcelImportService(database.Context);
        var upload = CreateWorkbook(
            ["MaSanPham", "TenSanPham", "Gia"],
            ["NEW", "Replacement", "25"]);

        var result = await service.ImportAsync(upload, "Product", "overwrite");

        Assert.True(result.Success);
        Assert.Equal(1, result.ImportedRecords);
        Assert.Null(await database.Context.Products.FindAsync("OLD"));
        Assert.NotNull(await database.Context.Products.FindAsync("NEW"));
        Assert.Equal(facultyCount, await database.Context.Faculties.CountAsync());
    }

    [Fact]
    public async Task PreviewReportsBadWorkbookAndMissingRequiredColumn()
    {
        await using var database = await CreateDatabaseAsync();
        var service = new ExcelImportService(database.Context);
        var invalidUpload = new FormFile(
            new MemoryStream(Encoding.UTF8.GetBytes("not an Excel workbook")),
            0,
            "not an Excel workbook".Length,
            "file",
            "bad.xlsx");

        var invalidFileResult = await service.PreviewAsync(invalidUpload, "Product", "append");
        Assert.False(invalidFileResult.Success);
        Assert.Contains(invalidFileResult.Errors, error =>
            error.Message.Contains("workbook .xlsx", StringComparison.OrdinalIgnoreCase));

        var missingColumnUpload = CreateWorkbook(
            ["TenSanPham", "Gia"],
            ["Missing key", "5"]);
        var missingColumnResult = await service.PreviewAsync(missingColumnUpload, "Product", "append");

        Assert.False(missingColumnResult.Success);
        Assert.Contains(missingColumnResult.Errors, error => error.Column == "MaSanPham");
    }

    [Fact]
    public async Task PreviewReportsInvalidForeignKey()
    {
        await using var database = await CreateDatabaseAsync();
        var service = new ExcelImportService(database.Context);
        var upload = CreateWorkbook(
            ["ClassId", "ClassCode", "CourseId", "AcademicYear", "Semester"],
            ["1", "CS-1", "999", "2026-2027", "1"]);

        var result = await service.PreviewAsync(upload, "CourseClasses", "append");

        Assert.False(result.Success);
        Assert.Contains(result.Errors, error =>
            error.Row == 2 &&
            error.Column == "CourseId" &&
            error.Message.Contains("khóa ngoại", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task OverwriteIsBlockedWhenItWouldBreakExistingForeignKeys()
    {
        await using var database = await CreateDatabaseAsync();
        var course = new Course
        {
            CourseId = 1,
            CourseCode = "CS",
            CourseName = "Computer Science",
            Credits = 3
        };
        database.Context.Courses.Add(course);
        database.Context.CourseClasses.Add(new CourseClass
        {
            ClassId = 1,
            ClassCode = "CS-1",
            CourseId = course.CourseId,
            AcademicYear = "2026-2027",
            Semester = 1
        });
        await database.Context.SaveChangesAsync();
        var service = new ExcelImportService(database.Context);
        var upload = CreateWorkbook(
            ["CourseId", "CourseCode", "CourseName", "Credits"],
            ["2", "MATH", "Mathematics", "3"]);

        var result = await service.ImportAsync(upload, "Courses", "overwrite");

        Assert.False(result.Success);
        Assert.Contains(result.Errors, error => error.Message.Contains("đang tham chiếu", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(await database.Context.Courses.FindAsync(1));
        Assert.Equal(1, await database.Context.CourseClasses.CountAsync());
    }

    [Fact]
    public async Task DatabaseFailureRollsBackEarlierRowsInOverwrite()
    {
        await using var database = await CreateDatabaseAsync();
        database.Context.Products.Add(new Product
        {
            MaSanPham = "OLD",
            TenSanPham = "Old item",
            Gia = 5
        });
        await database.Context.SaveChangesAsync();
        await database.Context.Database.ExecuteSqlRawAsync(
            """
            CREATE TRIGGER FailSecondProductInsert
            BEFORE INSERT ON Product
            WHEN NEW.MaSanPham = 'P2'
            BEGIN
                SELECT RAISE(ABORT, 'forced failure');
            END;
            """);
        var service = new ExcelImportService(database.Context);
        var upload = CreateWorkbook(
            ["MaSanPham", "TenSanPham", "Gia"],
            ["P1", "First", "1"],
            ["P2", "Second", "2"],
            ["P3", "Third", "3"]);

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            service.ImportAsync(upload, "Product", "overwrite"));

        Assert.Equal("OLD", Assert.Single(await database.Context.Products.Select(product => product.MaSanPham).ToListAsync()));
    }

    [Fact]
    public void ImportControllerRequiresAdminAndDoesNotExposeIdentityTables()
    {
        var authorization = typeof(ExcelImportController).GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .Single();
        Assert.Equal("Admin", authorization.Roles);

        var modelOptions = CreateModelOptions();
        using var context = new ApplicationDbContext(modelOptions);
        var options = new ExcelImportService(context).GetTables();
        var tables = options.Select(table => table.Name).ToHashSet();
        Assert.True(tables.SetEquals(
            new[]
            {
                "ClassEnrollments",
                "CourseClasses",
                "Courses",
                "ExamSchedules",
                "Faculties",
                "LecturerAssignments",
                "Permissions",
                "Product",
                "RolePermissions",
                "StudentScores",
                "Students"
            }));
        Assert.DoesNotContain("AspNetUsers", tables);
        Assert.DoesNotContain("AspNetRoles", tables);

        var positions = options.Select((table, index) => (table.Name, index))
            .ToDictionary(item => item.Name, item => item.index);
        foreach (var entity in context.Model.GetEntityTypes())
        {
            var dependentTable = entity.GetTableName();
            if (dependentTable is null || !tables.Contains(dependentTable))
            {
                continue;
            }

            foreach (var foreignKey in entity.GetForeignKeys())
            {
                var principalTable = foreignKey.PrincipalEntityType.GetTableName();
                if (principalTable is not null && positions.TryGetValue(principalTable, out var principalPosition))
                {
                    Assert.True(principalPosition < positions[dependentTable]);
                }
            }
        }
    }

    private static async Task<TestDatabase> CreateDatabaseAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var context = new ApplicationDbContext(CreateModelOptions(connection));
        await context.Database.EnsureCreatedAsync();
        return new TestDatabase(connection, context);
    }

    private static DbContextOptions<ApplicationDbContext> CreateModelOptions(SqliteConnection? connection = null)
    {
        var builder = new DbContextOptionsBuilder<ApplicationDbContext>();
        if (connection is null)
        {
            builder.UseSqlite("Data Source=:memory:");
        }
        else
        {
            builder.UseSqlite(connection);
        }

        return builder.Options;
    }

    private static FormFile CreateWorkbook(string[] headers, params string[][] rows)
    {
        var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(archive, "xl/workbook.xml",
                """<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Sheet1" sheetId="1" r:id="rId1"/></sheets></workbook>""");
            WriteEntry(archive, "xl/_rels/workbook.xml.rels",
                """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/></Relationships>""");

            var worksheet = new StringBuilder(
                """<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>""");
            AppendRow(worksheet, 1, headers);
            for (var index = 0; index < rows.Length; index++)
            {
                AppendRow(worksheet, index + 2, rows[index]);
            }

            worksheet.Append("</sheetData></worksheet>");
            WriteEntry(archive, "xl/worksheets/sheet1.xml", worksheet.ToString());
        }

        stream.Position = 0;
        return new FormFile(stream, 0, stream.Length, "file", "import.xlsx")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
        };
    }

    private static void AppendRow(StringBuilder worksheet, int row, IReadOnlyList<string> values)
    {
        worksheet.Append("<row r=\"").Append(row).Append("\">");
        for (var column = 0; column < values.Count; column++)
        {
            var reference = $"{ColumnName(column + 1)}{row}";
            worksheet.Append("<c r=\"").Append(reference).Append("\" t=\"inlineStr\"><is><t>")
                .Append(SecurityElement.Escape(values[column]))
                .Append("</t></is></c>");
        }

        worksheet.Append("</row>");
    }

    private static string ColumnName(int column)
    {
        var result = new StringBuilder();
        while (column > 0)
        {
            column--;
            result.Insert(0, (char)('A' + column % 26));
            column /= 26;
        }

        return result.ToString();
    }

    private static void WriteEntry(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }

    private sealed class TestDatabase(SqliteConnection connection, ApplicationDbContext context) : IAsyncDisposable
    {
        public ApplicationDbContext Context { get; } = context;

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
