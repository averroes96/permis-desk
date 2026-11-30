using System;

namespace AutoEcole.Application
{
    public interface IClock
    {
        DateTime Now { get; }
    }

    public sealed class SystemClock : IClock
    {
        public DateTime Now => DateTime.Now;
    }

    public sealed class MutableClock : IClock
    {
        public DateTime Now { get; set; }
    }
}
