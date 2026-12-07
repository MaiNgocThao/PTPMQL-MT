using DemoMVC1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace DemoMVC1.Controllers;

[Authorize(Roles = "Admin")]
public sealed class ExcelImportController(
    ExcelImportService importService,
    ILogger<ExcelImportController> logger) : Controller
{
    private const long MaximumUploadSize = 10 * 1024 * 1024;
    private const long MaximumRequestSize = MaximumUploadSize + 64 * 1024;

    [HttpGet]
    public IActionResult Index()
    {
        return View(importService.GetTables());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaximumRequestSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaximumRequestSize)]
    public async Task<IActionResult> Preview(
        IFormFile? file,
        string tableName,
        string mode,
        CancellationToken cancellationToken)
    {
        if (file is null)
        {
            LogActivity("preview-rejected", tableName, mode, false, 0);
            return BadRequest(new { message = "Vui lòng chọn tệp .xlsx." });
        }

        try
        {
            var result = await importService.PreviewAsync(file, tableName, mode, cancellationToken);
            LogActivity("preview", tableName, mode, result.Success, result.ImportedRecords);
            return Json(result);
        }
        catch (ArgumentException exception)
        {
            logger.LogWarning(
                "Excel import preview rejected. User {UserId} ({UserName}); table {Table}; mode {Mode}; reason {Reason}; at {OccurredAt}.",
                UserId,
                UserName,
                tableName,
                mode,
                exception.Message,
                DateTimeOffset.UtcNow);
            return BadRequest(new { message = exception.Message });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaximumRequestSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaximumRequestSize)]
    public async Task<IActionResult> Import(
        IFormFile? file,
        string tableName,
        string mode,
        bool confirmOverwrite,
        CancellationToken cancellationToken)
    {
        if (file is null)
        {
            LogActivity("import-rejected", tableName, mode, false, 0);
            return BadRequest(new { message = "Vui lòng chọn lại tệp .xlsx." });
        }

        if (mode == "overwrite" && !confirmOverwrite)
        {
            LogActivity("import-rejected", tableName, mode, false, 0);
            return BadRequest(new { message = "Cần xác nhận lần cuối trước khi ghi đè dữ liệu." });
        }

        try
        {
            var result = await importService.ImportAsync(file, tableName, mode, cancellationToken);
            LogActivity("import", tableName, mode, result.Success, result.ImportedRecords);
            return Json(result);
        }
        catch (ArgumentException exception)
        {
            logger.LogWarning(
                "Excel import rejected. User {UserId} ({UserName}); table {Table}; mode {Mode}; reason {Reason}; at {OccurredAt}.",
                UserId,
                UserName,
                tableName,
                mode,
                exception.Message,
                DateTimeOffset.UtcNow);
            return BadRequest(new { message = exception.Message });
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(
                exception,
                "Excel import failed. User {UserId} ({UserName}); table {Table}; mode {Mode}; at {OccurredAt}. Transaction rolled back.",
                UserId,
                UserName,
                tableName,
                mode,
                DateTimeOffset.UtcNow);
            return Json(new
            {
                success = false,
                table = tableName,
                mode,
                importedRecords = 0,
                errors = new[]
                {
                    new ImportIssue(0, null, "Cơ sở dữ liệu từ chối dữ liệu. Toàn bộ giao dịch đã được hoàn tác.")
                }
            });
        }
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown";

    private string UserName => User.Identity?.Name ?? "unknown";

    private void LogActivity(string action, string tableName, string mode, bool success, int importedRecords)
    {
        logger.LogInformation(
            "Excel import {Action}. User {UserId} ({UserName}); table {Table}; mode {Mode}; success {Success}; imported {ImportedRecords}; at {OccurredAt}.",
            action,
            UserId,
            UserName,
            tableName,
            mode,
            success,
            importedRecords,
            DateTimeOffset.UtcNow);
    }
}
