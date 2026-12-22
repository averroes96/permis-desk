using System;
using System.Linq;

namespace AutoEcole.Application
{
    /// <summary>The permission codes of the permissions table. A role has a set of them (role_permissions).</summary>
    public static class Permissions
    {
        public const string CandidatesRead = "candidates.read";
        public const string CandidatesWrite = "candidates.write";
        public const string DocumentsWrite = "documents.write";
        public const string ScheduleWrite = "schedule.write";
        public const string LessonsRecord = "lessons.record";
        public const string FinanceRead = "finance.read";
        public const string FinanceWrite = "finance.write";
        public const string FinanceReverse = "finance.reverse";
        public const string ProgrammesManage = "programmes.manage";
        public const string UsersManage = "users.manage";
        public const string SettingsManage = "settings.manage";
        public const string BackupCreate = "backup.create";
        public const string BackupRestore = "backup.restore";

        /// <summary>Exam sessions: create, put candidates on them, record results, withdraw (migration 8).</summary>
        public const string ExamsManage = "exams.manage";

        /// <summary>Move a candidate to another phase by hand, outside an exam result (migration 8).</summary>
        public const string PhaseOverride = "phase.override";
    }

    /// <summary>Which screens a role sees in the sidebar. Aujourd'hui is everyone's.</summary>
    public static class Screens
    {
        public const string Home = "home";
        public const string Candidates = "candidates";

        /// <summary>Code de la route: classroom sessions, candidate practice and mock exams.</summary>
        public const string Code = "code";
        public const string Exams = "sessions";
        public const string Planning = "lessons";
        public const string Ledger = "ledger";
        public const string Documents = "documents";
        public const string Settings = "settings";

        /// <summary>The permissions that open a screen: any one of them is enough.</summary>
        public static string[] Requires(string screen)
        {
            switch (screen)
            {
                case Candidates:
                case Code:
                    return new[] { Permissions.CandidatesRead };
                case Exams:
                    return new[] { Permissions.ExamsManage };
                case Planning:
                    return new[] { Permissions.ScheduleWrite, Permissions.LessonsRecord };
                case Ledger:
                    return new[] { Permissions.FinanceRead };
                case Documents:
                    return new[] { Permissions.DocumentsWrite, Permissions.FinanceRead };
                case Settings:
                    return new[] { Permissions.SettingsManage };
                default:
                    return Array.Empty<string>();
            }
        }

        public static bool CanOpen(Func<string, bool> has, string screen)
        {
            var required = Requires(screen);
            return required.Length == 0 || required.Any(has);
        }
    }
}
