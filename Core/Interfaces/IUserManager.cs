using System.Runtime.Versioning;

namespace Core.Interfaces
{
    public interface IUserManager
    {
        event Action<string>? JumpscareChanged;
        event Action<int>? JumpscareChanceChanged;
        event Action<bool>? HideTrayIconChanged;
        int GetJumpscareChance();
        string GetSelectedJumpscare();
        bool IsTrayIconHidden();

        [SupportedOSPlatform("windows")]
        bool IsAutostartEnabled();
        void SetJumpscareChance(int chance);
        void SetSelectedJumpscare(string jumpscare);
        void SetHideTrayIcon(bool hide);

        [SupportedOSPlatform("windows")]
        void SetAutostart(bool enable);
        void Reset();
    }
}
