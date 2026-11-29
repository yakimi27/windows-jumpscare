using Core.ConfigModels;
using Core.Interfaces;
using Core.Services;

namespace Core.Managers
{
    public class JumpscareManager : IJumpscareManager
    {
        private readonly IConfigService _configService;
        private JumpscareModel.JumpscareList _jumpscareList;

        public JumpscareManager(IConfigService configService)
        {
            _configService = configService;
            _jumpscareList = _configService.Load<JumpscareModel.JumpscareList>(_configService.JumpscareConfigFilePath) ?? new JumpscareModel.JumpscareList { Jumpscares = [] };
            _jumpscareList.Jumpscares ??= [];
            foreach (var jumpscare in _jumpscareList.Jumpscares)
            {
                jumpscare.FramePaths ??= [];
            }
        }

        public IReadOnlyList<JumpscareModel.Jumpscare> GetAll() => _jumpscareList.Jumpscares;

        public JumpscareModel.Jumpscare? GetByName(string name) =>
            _jumpscareList.Jumpscares.FirstOrDefault(j => j.Name == name)
            ?? _jumpscareList.Jumpscares.FirstOrDefault(j => string.Equals(j.Name, name, StringComparison.OrdinalIgnoreCase));

        public JumpscareModel.Jumpscare? GetFirstValidJumpscare() => _jumpscareList.Jumpscares.FirstOrDefault(j => !string.IsNullOrWhiteSpace(j.Name));

        public string? GetFirstValidJumpscareName() => GetFirstValidJumpscare()?.Name;

        public void Add(JumpscareModel.Jumpscare jumpscare)
        {
            ArgumentNullException.ThrowIfNull(jumpscare);
            if (string.IsNullOrWhiteSpace(jumpscare.Name))
                throw new ArgumentException("Jumpscare name cannot be empty.", nameof(jumpscare));
            if (_jumpscareList.Jumpscares.Any(j => string.Equals(j.Name, jumpscare.Name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"Jumpscare '{jumpscare.Name}' already exists.");

            jumpscare.FramePaths ??= [];
            _jumpscareList.Jumpscares.Add(jumpscare);
            Save();
        }

        public void Remove(string name)
        {
            var jumpscare = GetByName(name) ?? throw new KeyNotFoundException($"Jumpscare '{name}' not found.");
            _jumpscareList.Jumpscares.Remove(jumpscare);
            Save();
        }

        public void Update(JumpscareModel.Jumpscare updated)
        {
            ArgumentNullException.ThrowIfNull(updated);
            var existing = GetByName(updated.Name) ?? throw new KeyNotFoundException($"Jumpscare '{updated.Name}' not found");

            existing.AssetsPath = updated.AssetsPath;
            existing.FrameAmount = updated.FrameAmount;
            existing.FrameFrequency = updated.FrameFrequency;
            existing.IsCustom = updated.IsCustom;
            existing.FramePaths = updated.FramePaths ?? [];
            existing.AudioPath = updated.AudioPath;
            Save();
        }


        private void Save() => _configService.Save(_configService.JumpscareConfigFilePath, _jumpscareList);
    }
}
