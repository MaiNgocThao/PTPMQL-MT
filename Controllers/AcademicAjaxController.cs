using DemoMVC1.Models;
using Microsoft.AspNetCore.Mvc;

namespace DemoMVC1.Controllers;

public abstract class AcademicAjaxController : Controller
{
    protected static string SearchPattern(string value) =>
        $"%{value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal)}%";

    protected bool IsAjaxRequest =>
        string.Equals(
            Request.Headers["X-Requested-With"],
            "XMLHttpRequest",
            StringComparison.OrdinalIgnoreCase);

    protected IActionResult InvalidForm(object model)
    {
        if (!IsAjaxRequest)
        {
            return View(model);
        }

        var result = PartialView("_FormModal", model);
        result.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return result;
    }

    protected IActionResult SaveSucceeded(string message) =>
        IsAjaxRequest
            ? Ok(new { message })
            : RedirectToAction("Index");

    protected IActionResult DeleteSucceeded(string message) =>
        IsAjaxRequest
            ? Ok(new { message })
            : RedirectToAction("Index");

    protected IActionResult ConflictResponse(string message) =>
        IsAjaxRequest
            ? Conflict(new { message })
            : RedirectToAction("Index");
}
