using System;

namespace AutoEcole.Application
{
    public sealed class IdleLock
    {
        private readonly IClock _clock;
        private DateTime _lastActivity;

        public IdleLock(IClock clock)
        {
            _clock = clock;
            _lastActivity = clock.Now;
        }

        public bool IsLocked { get; private set; }

        public void RecordActivity()
        {
            if (!IsLocked)
            {
                _lastActivity = _clock.Now;
            }
        }

        public void Tick(int timeoutMinutes)
        {
            if (IsLocked || timeoutMinutes < 1)
            {
                return;
            }

            if (_clock.Now - _lastActivity >= TimeSpan.FromMinutes(timeoutMinutes))
            {
                IsLocked = true;
            }
        }

        public void Unlock()
        {
            IsLocked = false;
            _lastActivity = _clock.Now;
        }
    }
}
