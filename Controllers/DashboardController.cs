using DemoMVC1.Models;
using DemoMVC1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DemoMVC1.Controllers;

[Authorize]
public sealed class DashboardController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        var isDemoAccount = User.HasClaim(DemoAccountService.DemoClaimType, "true");
        var model = User.IsInRole("Admin")
            ? new DashboardViewModel(
                "Admin",
                "Quản trị viên",
                "Tổng quan hệ thống và các công cụ quản trị.",
                isDemoAccount,
                [
                    Link("Sinh viên", "Quản lý hồ sơ sinh viên.", "Student"),
                    Link("Điểm", "Tra cứu điểm toàn hệ thống.", "StudentScore"),
                    Link("Môn học", "Quản lý môn học.", "Course"),
                    Link("Lớp học phần", "Quản lý lớp học phần.", "CourseClass"),
                    Link("Báo cáo", "Xem thống kê và báo cáo.", "Report"),
                    Link("Tài khoản", "Quản lý tài khoản Identity.", "UserManagement"),
                    Link("Vai trò và quyền", "Quản lý Role và Permission.", "Role"),
                    Link("Nhập Excel", "Xem trước và nhập bảng nghiệp vụ.", "ExcelImport")
                ])
            : User.IsInRole("AcademicStaff")
                ? new DashboardViewModel(
                    "AcademicStaff",
                    "Phòng đào tạo",
                    "Quản lý dữ liệu học vụ và theo dõi kết quả đào tạo.",
                    isDemoAccount,
                    [
                        Link("Sinh viên", "Tra cứu hồ sơ sinh viên.", "Student"),
                        Link("Khoa", "Tra cứu thông tin khoa.", "Faculty"),
                        Link("Môn học", "Quản lý môn học.", "Course"),
                        Link("Lớp học phần", "Quản lý lớp học phần.", "CourseClass"),
                        Link("Ghi danh", "Theo dõi sinh viên đăng ký lớp.", "ClassEnrollment"),
                        Link("Điểm", "Tra cứu kết quả học tập.", "StudentScore"),
                        Link("Lịch thi", "Quản lý lịch thi.", "ExamSchedule"),
                        Link("Báo cáo", "Xem thống kê đào tạo.", "Report")
                    ])
                : User.IsInRole("Lecturer")
                    ? new DashboardViewModel(
                        "Lecturer",
                        "Giảng viên",
                        "Theo dõi điểm và thông tin các lớp được phân công.",
                        isDemoAccount,
                        [
                            Link("Điểm lớp được phân công", "Xem điểm trong phạm vi lớp của bạn.", "StudentScore"),
                            Link("Khoa", "Tra cứu thông tin khoa.", "Faculty"),
                            new DashboardLink("Bài học", "Mở nội dung hướng dẫn.", "Lesson", "Lesson1")
                        ])
                    : User.IsInRole("Student")
                        ? new DashboardViewModel(
                            "Student",
                            "Sinh viên",
                            "Xem hồ sơ, điểm và lịch thi gắn với tài khoản của bạn.",
                            isDemoAccount,
                            [
                                Link("Hồ sơ của tôi", "Xem thông tin sinh viên đã liên kết.", "StudentPortal"),
                                new DashboardLink("Điểm của tôi", "Tra cứu điểm cá nhân.", "StudentPortal", "Grades"),
                                new DashboardLink("Lịch thi của tôi", "Tra cứu lịch thi cá nhân.", "StudentPortal", "Exams"),
                                new DashboardLink("Bài học", "Mở nội dung hướng dẫn.", "Lesson", "Lesson1")
                            ])
                        : null;

        return model is null ? Forbid() : View(model);
    }

    private static DashboardLink Link(
        string title,
        string description,
        string controller) =>
        new(title, description, controller, "Index");
}
