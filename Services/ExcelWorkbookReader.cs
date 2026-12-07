using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace DemoMVC1.Services;

internal sealed record ExcelWorksheet(IReadOnlyList<string> Headers, IReadOnlyList<ExcelDataRow> Rows);

internal sealed record ExcelDataRow(int Number, IReadOnlyDictionary<string, string> Values);

internal static class ExcelWorkbookReader
{
    private const long MaximumFileSize = 10 * 1024 * 1024;
    private const long MaximumExpandedSize = 40 * 1024 * 1024;
    private const int MaximumRows = 25000;
    private static readonly XNamespace SpreadsheetNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelationshipNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationshipNamespace = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static async Task<ExcelWorksheet> ReadAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file.Length == 0 || file.Length > MaximumFileSize)
        {
            throw new InvalidDataException("Tệp Excel phải có dung lượng từ 1 byte đến 10 MB.");
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Chỉ hỗ trợ tệp .xlsx; định dạng .xls không được hỗ trợ.");
        }

        await using var upload = file.OpenReadStream();
        using var archive = OpenArchive(upload);
        if (archive.Entries.Count > 256 ||
            archive.Entries.Sum(entry => entry.Length) > MaximumExpandedSize)
        {
            throw new InvalidDataException("Tệp Excel vượt quá giới hạn cấu trúc an toàn.");
        }

        var workbookEntry = archive.GetEntry("xl/workbook.xml")
            ?? throw new InvalidDataException("Tệp không có cấu trúc sổ làm việc Excel hợp lệ.");
        var relationshipsEntry = archive.GetEntry("xl/_rels/workbook.xml.rels")
            ?? throw new InvalidDataException("Tệp Excel thiếu thông tin trang tính.");
        var workbook = await ReadXmlAsync(workbookEntry, 4 * 1024 * 1024, cancellationToken);
        var relationships = await ReadXmlAsync(relationshipsEntry, 2 * 1024 * 1024, cancellationToken);
        var sheet = workbook.Root?
            .Element(SpreadsheetNamespace + "sheets")?
            .Elements(SpreadsheetNamespace + "sheet")
            .FirstOrDefault()
            ?? throw new InvalidDataException("Tệp Excel không có trang tính.");
        var relationshipId = (string?)sheet.Attribute(RelationshipNamespace + "id");
        var relationship = relationships.Root?
            .Elements(PackageRelationshipNamespace + "Relationship")
            .FirstOrDefault(item => (string?)item.Attribute("Id") == relationshipId);
        var target = (string?)relationship?.Attribute("Target");
        if (string.IsNullOrWhiteSpace(target) ||
            string.Equals((string?)relationship?.Attribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Không thể đọc trang tính Excel.");
        }

        target = target.Replace('\\', '/');
        if (target.Split('/').Any(segment => segment == "..") || target.Contains(':'))
        {
            throw new InvalidDataException("Đường dẫn trang tính trong tệp Excel không hợp lệ.");
        }

        var worksheetPath = target.StartsWith("/", StringComparison.Ordinal)
            ? target.TrimStart('/')
            : target.StartsWith("xl/", StringComparison.Ordinal)
                ? target
                : $"xl/{target}";
        var worksheetEntry = archive.GetEntry(worksheetPath)
            ?? throw new InvalidDataException("Không tìm thấy dữ liệu trang tính Excel.");
        var sharedStrings = new List<string>();
        var sharedStringsEntry = archive.GetEntry("xl/sharedStrings.xml");
        if (sharedStringsEntry is not null)
        {
            var sharedDocument = await ReadXmlAsync(sharedStringsEntry, 16 * 1024 * 1024, cancellationToken);
            sharedStrings.AddRange(sharedDocument.Root?
                .Elements(SpreadsheetNamespace + "si")
                .Select(item => string.Concat(item.Descendants(SpreadsheetNamespace + "t").Select(text => text.Value)))
                ?? []);
        }

        var worksheet = await ReadXmlAsync(worksheetEntry, 16 * 1024 * 1024, cancellationToken);
        var rawRows = new List<(int Number, SortedDictionary<int, string> Cells)>();
        foreach (var row in worksheet.Descendants(SpreadsheetNamespace + "row"))
        {
            var rowNumber = int.TryParse((string?)row.Attribute("r"), NumberStyles.None, CultureInfo.InvariantCulture, out var parsedNumber)
                ? parsedNumber
                : rawRows.Count + 1;
            var cells = new SortedDictionary<int, string>();
            foreach (var cell in row.Elements(SpreadsheetNamespace + "c"))
            {
                var columnNumber = GetColumnNumber((string?)cell.Attribute("r"));
                var type = (string?)cell.Attribute("t");
                var value = type switch
                {
                    "inlineStr" => string.Concat(cell.Descendants(SpreadsheetNamespace + "t").Select(text => text.Value)),
                    "s" => GetSharedString(cell.Element(SpreadsheetNamespace + "v")?.Value, sharedStrings),
                    _ => cell.Element(SpreadsheetNamespace + "v")?.Value ?? string.Empty
                };
                cells[columnNumber] = value;
            }

            if (cells.Values.Any(value => !string.IsNullOrWhiteSpace(value)))
            {
                rawRows.Add((rowNumber, cells));
                if (rawRows.Count > MaximumRows + 1)
                {
                    throw new InvalidDataException($"Tệp Excel vượt quá giới hạn {MaximumRows} dòng dữ liệu.");
                }
            }
        }

        if (rawRows.Count < 2)
        {
            throw new InvalidDataException("Tệp Excel cần có hàng tiêu đề và ít nhất một hàng dữ liệu.");
        }

        var headerCells = rawRows[0].Cells;
        var headers = headerCells.Values.Select(value => value.Trim()).ToArray();
        if (headers.Length == 0 || headers.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidDataException("Tên cột trong hàng tiêu đề không được để trống.");
        }

        var rows = new List<ExcelDataRow>(rawRows.Count - 1);
        foreach (var (number, cells) in rawRows.Skip(1))
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var headerIndex = 0;
            foreach (var cell in headerCells.Keys)
            {
                values[headers[headerIndex++]] = cells.TryGetValue(cell, out var value) ? value.Trim() : string.Empty;
            }

            rows.Add(new ExcelDataRow(number, values));
        }

        return new ExcelWorksheet(headers, rows);
    }

    private static async Task<XDocument> ReadXmlAsync(
        ZipArchiveEntry entry,
        long maximumCharacters,
        CancellationToken cancellationToken)
    {
        await using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = maximumCharacters,
            MaxCharactersFromEntities = 0,
            Async = true
        });
        return await XDocument.LoadAsync(reader, LoadOptions.None, cancellationToken);
    }

    private static ZipArchive OpenArchive(Stream stream)
    {
        try
        {
            return new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
        }
        catch (InvalidDataException)
        {
            throw new InvalidDataException("Nội dung tệp không phải workbook .xlsx hợp lệ.");
        }
    }

    private static string GetSharedString(string? indexText, IReadOnlyList<string> sharedStrings)
    {
        if (!int.TryParse(indexText, NumberStyles.None, CultureInfo.InvariantCulture, out var index) ||
            index < 0 ||
            index >= sharedStrings.Count)
        {
            throw new InvalidDataException("Tệp Excel tham chiếu đến chuỗi dùng chung không hợp lệ.");
        }

        return sharedStrings[index];
    }

    private static int GetColumnNumber(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            throw new InvalidDataException("Ô trong tệp Excel thiếu địa chỉ cột.");
        }

        var column = 0;
        foreach (var character in reference)
        {
            if (character is < 'A' or > 'Z' and < 'a' or > 'z')
            {
                break;
            }

            var upper = char.ToUpperInvariant(character);
            column = checked(column * 26 + upper - 'A' + 1);
        }

        if (column < 1)
        {
            throw new InvalidDataException("Địa chỉ cột trong tệp Excel không hợp lệ.");
        }

        return column;
    }
}
