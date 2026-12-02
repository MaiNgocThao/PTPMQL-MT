using System;
using System.Collections.Generic;

namespace DemoMVC1.Security
{
    public static class PermissionCodes
    {
        public const string Prefix = "Permission:";

        private static readonly HashSet<string> BuiltInCodes =
        [
            UsersManage,
            RolesManage,
            PermissionsManage,
            LecturerAssignmentsManage,
            StudentsRead,
            StudentsCreate,
            StudentsUpdate,
            StudentsDelete,
            StudentsReadSelf,
            FacultiesRead,
            FacultiesCreate,
            FacultiesUpdate,
            FacultiesDelete,
            GradesRead,
            GradesCreate,
            GradesUpdate,
            GradesDelete,
            GradesReadSelf,
            CoursesManage,
            ClassesManage,
            ExamsManage,
            ExamsReadSelf,
            ReportsRead,
            ProductsRead,
            ProductsCreate,
            ProductsUpdate,
            ProductsDelete,
            LessonsRead
        ];

        public static bool IsBuiltIn(string code) => BuiltInCodes.Contains(code);

        public const string UsersManage = "users.manage";
        public const string RolesManage = "roles.manage";
        public const string PermissionsManage = "permissions.manage";
        public const string LecturerAssignmentsManage = "lecturer-assignments.manage";

        public const string StudentsRead = "students.read";
        public const string StudentsCreate = "students.create";
        public const string StudentsUpdate = "students.update";
        public const string StudentsDelete = "students.delete";
        public const string StudentsReadSelf = "students.read.self";

        public const string FacultiesRead = "faculties.read";
        public const string FacultiesCreate = "faculties.create";
        public const string FacultiesUpdate = "faculties.update";
        public const string FacultiesDelete = "faculties.delete";

        public const string GradesRead = "grades.read";
        public const string GradesCreate = "grades.create";
        public const string GradesUpdate = "grades.update";
        public const string GradesDelete = "grades.delete";
        public const string GradesReadSelf = "grades.read.self";

        public const string CoursesManage = "courses.manage";
        public const string ClassesManage = "classes.manage";
        public const string ExamsManage = "exams.manage";
        public const string ExamsReadSelf = "exams.read.self";
        public const string ReportsRead = "reports.read";

        public const string ProductsRead = "products.read";
        public const string ProductsCreate = "products.create";
        public const string ProductsUpdate = "products.update";
        public const string ProductsDelete = "products.delete";

        public const string LessonsRead = "lessons.read";
    }
}
