using Core.ConfigModels;
using Core.Interfaces;
using Core.Services;
using System.Runtime.Versioning;

namespace Core.Managers
{
    public class UserManager : IUserManager
    {
        public event Action<string>? JumpscareChanged;
        public event Action<int>? JumpscareChanceChanged;
        public event Action<bool>? HideTrayIconChanged;
        private readonly IConfigService _configService;
        private UserModel _userModel;

        public const int DefaultJumpscareChance = Constants.DefaultJumpscareChance;

        public UserManager(IConfigService configService)
        {
            _configService = configService;
            _userModel = _configService.Load<UserModel>(_configService.UserConfigFilePath) ?? new UserModel();
            if (_userModel.JumpscareChance <= 0)
            {
                _userModel.JumpscareChance = DefaultJumpscareChance;
                Save();
            }
        }

        public int GetJumpscareChance() => _userModel.JumpscareChance;
        public string GetSelectedJumpscare() => _userModel.SelectedJumpscare;
        public bool IsTrayIconHidden() => _userModel.HideTrayIcon;
        [SupportedOSPlatform("windows")]
        public bool IsAutostartEnabled()
        {
            bool enabled = AutostartManager.IsAutostartEnabled();
            if (_userModel.IsAutostartEnabled != enabled)
            {
                _userModel.IsAutostartEnabled = enabled;
                Save();
            }
            return enabled;
        }

        [SupportedOSPlatform("windows")]
        public void SetAutostart(bool enable)
        {
            _userModel.IsAutostartEnabled = enable;
            Save();
            AutostartManager.SetAutostart(enable);
        }

        public void SetJumpscareChance(int chance)
        {
            if (chance <= 0)
            {
                chance = DefaultJumpscareChance;
            }
            if (_userModel.JumpscareChance != chance)
            {
                _userModel.JumpscareChance = chance;
                Save();
                JumpscareChanceChanged?.Invoke(chance);
            }
        }

        public void SetSelectedJumpscare(string jumpscare)
        {
            if (_userModel.SelectedJumpscare != jumpscare)
            {
                _userModel.SelectedJumpscare = jumpscare;
                Save();
                JumpscareChanged?.Invoke(jumpscare);
            }
        }

        public void SetHideTrayIcon(bool hide)
        {
            if (_userModel.HideTrayIcon != hide)
            {
                _userModel.HideTrayIcon = hide;
                Save();
                HideTrayIconChanged?.Invoke(hide);
            }
        }

        public void Reset()
        {
            _userModel = new UserModel();
            Save();
            if (OperatingSystem.IsWindows())
            {
                AutostartManager.SetAutostart(false);
            }
            JumpscareChanged?.Invoke(_userModel.SelectedJumpscare);
            JumpscareChanceChanged?.Invoke(_userModel.JumpscareChance);
            HideTrayIconChanged?.Invoke(_userModel.HideTrayIcon);
        }

        private void Save() => _configService.Save(_configService.UserConfigFilePath, _userModel);
    }
}
