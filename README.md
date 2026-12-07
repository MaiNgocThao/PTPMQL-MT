# PTPMQL-MT
# Bài 1
1. Lệnh tạo MVC mới : dotnet new mvc -o Tên Project
2. Xem lịch sử chỉnh sửa git log --oneline
3. Tạo nhánh trong github : git branch + Tên nhánh
    3.1 Chuyển nhánh : git checkout + Tên nhánh
    3.2 Tạo và chuyển nhánh trong 1 : git checkout -b + Tên
    3.3 Xóa nhánh : git branch -d Tên
    3.4 Muốn đưa code vào main : git switch main
                                git merge develop
4. Lệnh reset :
    4.1 git reset --soft HEAD~1 : Bỏ commit nhưng giữ lại code
    4.2 git reset --hard HEAD~1
5. Git remote
    5.1 git remote -v : Kiểm tra remote
    5.2 Thêm git git remote add origin + Link
    Đổi tên branch : git branch -M main
    Push lần đầu git push -u origin main
6.Lệnh tạo Controller mới : ac_controller

7. Cấu trúc pattern: "{controller=Home}/{action=Index}

## Cấu hình tài khoản Admin khởi tạo

Khi ứng dụng cần tạo tài khoản Admin lần đầu, hãy cấu hình `Identity:BootstrapAdminPassword` bằng .NET User Secrets hoặc biến môi trường `Identity__BootstrapAdminPassword`. Không đặt mật khẩu này trực tiếp trong mã nguồn hoặc `appsettings.json`. Nếu database đã có tài khoản Admin, không cần cấu hình giá trị bootstrap.

## Nhập dữ liệu Excel

Admin có thể mở **Nhập Excel** trên thanh điều hướng để xem trước và nhập dữ liệu vào các bảng `Students`, `StudentScores`, `Courses`, `CourseClasses`, `ClassEnrollments`, `LecturerAssignments`, `ExamSchedules`, `Product`, `Faculties`, `Permissions` và `RolePermissions`.

Tệp phải là workbook `.xlsx` (tối đa 10 MB), có tên cột trùng với tên thuộc tính dữ liệu của bảng. Nhập các bảng cha trước bảng con; mọi khóa ngoại phải tham chiếu tới bản ghi đã tồn tại. Các bảng Identity không được nhập. Chế độ **Ghi bổ sung** bỏ qua bản ghi lỗi/trùng mà không ghi đè. **Ghi đè** thay thế nội dung bảng đã chọn trong một transaction và bị từ chối nếu xóa khóa đang được bảng khác tham chiếu. Định dạng `.xls` không được hỗ trợ.
