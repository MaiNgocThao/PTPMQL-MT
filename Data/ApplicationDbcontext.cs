using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using DemoMVC1.Models;

namespace DemoMVC1.Data
{
    public class ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : IdentityDbContext<IdentityUser, IdentityRole, string>(options)
    {
        public DbSet<Student> Students { get; set; } = default!;
        public DbSet<StudentScore> StudentScores { get; set; } = default!;
        public DbSet<Course> Courses { get; set; } = default!;
        public DbSet<CourseClass> CourseClasses { get; set; } = default!;
        public DbSet<ClassEnrollment> ClassEnrollments { get; set; } = default!;
        public DbSet<LecturerAssignment> LecturerAssignments { get; set; } = default!;
        public DbSet<ExamSchedule> ExamSchedules { get; set; } = default!;

        public DbSet<Product> Products { get; set; } = default!;

        public DbSet<Product> GetProduct()
        {
            return Products;
        }

        public void SetProduct(DbSet<Product> value)
        {
            Products = value;
        }

        public DbSet<Faculty> Faculties { get; set; } = default!;
        public DbSet<Permission> Permissions { get; set; } = default!;
        public DbSet<RolePermission> RolePermissions { get; set; } = default!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Product>().ToTable("Product");

            modelBuilder.Entity<Permission>()
                .HasIndex(permission => permission.Code)
                .IsUnique();

            modelBuilder.Entity<RolePermission>()
                .HasKey(rolePermission => new
                {
                    rolePermission.RoleId,
                    rolePermission.PermissionId
                });

            modelBuilder.Entity<RolePermission>()
                .HasOne(rolePermission => rolePermission.Role)
                .WithMany()
                .HasForeignKey(rolePermission => rolePermission.RoleId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RolePermission>()
                .HasOne(rolePermission => rolePermission.Permission)
                .WithMany(permission => permission.RolePermissions)
                .HasForeignKey(rolePermission => rolePermission.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Student>()
                .HasOne(student => student.Faculty)
                .WithMany(faculty => faculty.Students)
                .HasForeignKey(student => student.FacultyId)
                .IsRequired(false);

            modelBuilder.Entity<Student>()
                .HasIndex(student => student.IdentityUserId)
                .IsUnique();

            modelBuilder.Entity<Student>()
                .HasOne<IdentityUser>()
                .WithMany()
                .HasForeignKey(student => student.IdentityUserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Course>()
                .HasIndex(course => course.CourseCode)
                .IsUnique();

            modelBuilder.Entity<CourseClass>()
                .HasIndex(courseClass => courseClass.ClassCode)
                .IsUnique();

            modelBuilder.Entity<CourseClass>()
                .HasOne(courseClass => courseClass.Course)
                .WithMany(course => course.Classes)
                .HasForeignKey(courseClass => courseClass.CourseId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ClassEnrollment>()
                .HasKey(enrollment => new
                {
                    enrollment.ClassId,
                    enrollment.StudentCode
                });

            modelBuilder.Entity<ClassEnrollment>()
                .HasOne(enrollment => enrollment.CourseClass)
                .WithMany(courseClass => courseClass.Enrollments)
                .HasForeignKey(enrollment => enrollment.ClassId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ClassEnrollment>()
                .HasOne(enrollment => enrollment.Student)
                .WithMany()
                .HasForeignKey(enrollment => enrollment.StudentCode)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<LecturerAssignment>()
                .HasKey(assignment => new
                {
                    assignment.ClassId,
                    assignment.LecturerUserId
                });

            modelBuilder.Entity<LecturerAssignment>()
                .HasOne(assignment => assignment.CourseClass)
                .WithMany(courseClass => courseClass.LecturerAssignments)
                .HasForeignKey(assignment => assignment.ClassId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<LecturerAssignment>()
                .HasOne(assignment => assignment.Lecturer)
                .WithMany()
                .HasForeignKey(assignment => assignment.LecturerUserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ExamSchedule>()
                .HasOne(exam => exam.CourseClass)
                .WithMany(courseClass => courseClass.ExamSchedules)
                .HasForeignKey(exam => exam.ClassId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StudentScore>()
                .HasOne(score => score.Student)
                .WithMany()
                .HasForeignKey(score => score.StudentCode)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StudentScore>()
                .HasOne(score => score.CourseClass)
                .WithMany()
                .HasForeignKey(score => score.ClassId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StudentScore>()
                .HasIndex(score => new { score.ClassId, score.StudentCode })
                .IsUnique();

            // Thêm dữ liệu mẫu cho bảng Faculty
            modelBuilder.Entity<Faculty>().HasData(
            new Faculty { FacultyId =1, FacultyName = "Khoa Công nghệ thông tin" },
            new Faculty { FacultyId =2, FacultyName = "Khoa Dầu khí" },
            new Faculty { FacultyId =3, FacultyName = "Khoa Cơ - Điện" },
            new Faculty { FacultyId =4, FacultyName = "Khoa Xây dựng" },
            new Faculty { FacultyId =5, FacultyName = "Khoa Mỏ" },
            new Faculty { FacultyId =6, FacultyName = "Khoa Môi trường" },
            new Faculty { FacultyId =7, FacultyName = "Khoa Kinh tế - Quản trị kinh doanh" },
            new Faculty { FacultyId =8, FacultyName = "Khoa Khoa học và ký thuật Địa chất" },
            new Faculty { FacultyId =9, FacultyName = "Khoa Trắc địa - Bản đồ và Quản lý đất đai" },
            new Faculty { FacultyId =10, FacultyName = "Khoa Khoa học Cơ bản" },
            new Faculty { FacultyId =11, FacultyName = "Khoa Lý luận chính trị" },
            new Faculty { FacultyId =12, FacultyName = "Khoa Dầu khí" }
        
        );
        }
    }
}