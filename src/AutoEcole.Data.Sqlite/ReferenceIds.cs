using System;

namespace AutoEcole.Data.Sqlite
{
    public static class ReferenceIds
    {
        public static readonly Guid RoleOwner = Guid.Parse("11111111-1111-4111-8111-111111111111");
        public static readonly Guid RoleReceptionist = Guid.Parse("22222222-2222-4222-8222-222222222222");
        public static readonly Guid RoleInstructor = Guid.Parse("33333333-3333-4333-8333-333333333333");
        public static readonly Guid RoleAccountant = Guid.Parse("44444444-4444-4444-8444-444444444444");

        public static readonly Guid CategoryB = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
        public static readonly Guid ProgrammeB = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2");

        public static readonly Guid PaymentCash = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbb1");
        public static readonly Guid PaymentBankTransfer = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbb2");
    }
}
