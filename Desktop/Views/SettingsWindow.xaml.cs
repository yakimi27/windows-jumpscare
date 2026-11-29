using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Core;
using Core.ConfigModels;
using Core.Interfaces;
using Core.Managers;
using Core.Services;
using Microsoft.Win32;

namespace Desktop.Views
{
    public partial class SettingsWindow : Window
    {
        private readonly IConfigService _configService;
        private readonly IUserManager _userManager;
        private readonly IJumpscareManager _jumpscareManager;
        private readonly Loop? _loop;
		private bool _isLoading = true;
        private CancellationTokenSource? _previewCts;
        private FrameCache? _previewCache;
        private long _previewRequestId;

        private List<string> _pendingCustomFramePaths = [];
        private string _pendingCustomAssetsPath = string.Empty;
        private string? _pendingCustomAudioPath;

        internal SettingsWindow() : this(new ConfigService())
        {
        }

        internal SettingsWindow(IConfigService configService) 
			: this(configService, new UserManager(configService),
					new JumpscareManager(configService))
        {
        }

        internal SettingsWindow(IConfigService configService, IUserManager userManager, IJumpscareManager jumpscareManager)
			: this(configService, userManager, jumpscareManager, null)
        {
        }

        internal SettingsWindow(IConfigService configService, IUserManager userManager, IJumpscareManager jumpscareManager, Loop? loop)
        {
            _configService = configService;
            _userManager = userManager;
            _jumpscareManager = jumpscareManager;
            _loop = loop;

            InitializeComponent();
            InitializeControls();
            LoadSettings();
            _userManager.HideTrayIconChanged += OnHideTrayIconChanged;
        }

        #region Initialization & Settings Helper Scaffolds

        private void InitializeControls()
        {
            JumpscareComboBox.Items.Clear();
            var jumpscares = _jumpscareManager.GetAll();
            foreach (var jumpscare in jumpscares)
            {
                JumpscareComboBox.Items.Add(jumpscare.Name);
            }
        }

		private void LoadSettings(){

			_isLoading = true;

			try
			{
				var selectedJumpscare = _userManager.GetSelectedJumpscare();
				if (!string.IsNullOrEmpty(selectedJumpscare) && 
						JumpscareComboBox.Items.Contains(selectedJumpscare))
				{
					JumpscareComboBox.SelectedItem = selectedJumpscare;
				}
				else
				{
					var fallbackName = _jumpscareManager.GetFirstValidJumpscareName();
					if (!string.IsNullOrEmpty(fallbackName) && JumpscareComboBox.Items.Contains(fallbackName))
					{
						JumpscareComboBox.SelectedItem = fallbackName;
						_userManager.SetSelectedJumpscare(fallbackName);
					}
					else if (JumpscareComboBox.Items.Count > 0)
					{
						JumpscareComboBox.SelectedIndex = 0;
						if (JumpscareComboBox.SelectedItem is string fallbackFromItems)
						{
							_userManager.SetSelectedJumpscare(fallbackFromItems);
						}
					}
				}

				int chance = _userManager.GetJumpscareChance();
				FrequencySlider.Value = MapChanceToSliderValue(chance);
				PossibilityTextBox.Text = chance.ToString();

				AutostartSwitch.IsChecked = _userManager.IsAutostartEnabled();
				HideTrayIconSwitch.IsChecked = _userManager.IsTrayIconHidden();

				UpdateRemoveCustomButtonState();
				UpdateCharacterPreview();
			}
			finally
			{
				_isLoading = false;
			}
		}


        private void SaveSelectedJumpscare()
        {
            if (_isLoading) return;

            if (JumpscareComboBox.SelectedItem is string selectedName)
            {
                _userManager.SetSelectedJumpscare(selectedName);
            }
        }

        private void SaveJumpscareChance()
        {
            if (_isLoading) return;

            int chance = MapSliderValueToChance(FrequencySlider.Value);
            _isLoading = true;
            try
            {
                PossibilityTextBox.Text = chance.ToString();
            }
            finally
            {
                _isLoading = false;
            }
            _userManager.SetJumpscareChance(chance);
        }

        private void ApplyPossibilityTextInput()
        {
            if (_isLoading) return;

            string rawText = PossibilityTextBox.Text.Trim();
            int chance;
            if (long.TryParse(rawText, out long parsedValue))
            {
                chance = (int)Math.Clamp(parsedValue, 1L, int.MaxValue);
            }
            else
            {
                chance = _userManager.GetJumpscareChance();
                if (chance <= 0)
                {
                    chance = Constants.DefaultJumpscareChance;
                }
            }

            _isLoading = true;
            try
            {
                PossibilityTextBox.Text = chance.ToString();
                FrequencySlider.Value = MapChanceToSliderValue(chance);
            }
            finally
            {
                _isLoading = false;
            }

            _userManager.SetJumpscareChance(chance);
        }

        private async void UpdateCharacterPreview()
        {
            CancellationTokenSource? cts = null;
            FrameCache? localCache = null;
            bool assignedToPreviewCache = false;

            try
            {
                long requestId = ++_previewRequestId;

                try
                {
                    _previewCts?.Cancel();
                }
                catch (ObjectDisposedException)
                {
                }

                cts = new CancellationTokenSource();
                _previewCts = cts;
                var token = cts.Token;

                if (JumpscareComboBox.SelectedItem is not string selectedName)
                {
                    SetPreviewState(null);
                    _previewCache?.Release();
                    _previewCache = null;
                    return;
                }

                var jumpscare = _jumpscareManager.GetByName(selectedName);
                if (jumpscare == null || (string.IsNullOrEmpty(jumpscare.AssetsPath) && jumpscare.FramePaths.Count == 0))
                {
                    SetPreviewState(null);
                    _previewCache?.Release();
                    _previewCache = null;
                    return;
                }

                int frameIndex = 0;
                int frameDelay = jumpscare.FrameFrequency > 0 ? jumpscare.FrameFrequency : 50;

                localCache = new FrameCache(jumpscare, decodeWidth: 280);
                await localCache.PreloadAsync();

                if (token.IsCancellationRequested || _previewCts != cts || requestId != _previewRequestId)
                {
                    return;
                }

                var frames = localCache.Acquire();
                if (frames.Count == 0)
                {
                    bool isCustomOrLocal = IsCustomJumpscare(jumpscare);
                    SetPreviewState(null, isCustomOrLocal ? "Missing or moved local file(s)" : "Preview Thumbnail");
                    _previewCache?.Release();
                    _previewCache = null;
                    return;
                }

                _previewCache?.Release();
                _previewCache = localCache;
                assignedToPreviewCache = true;

                while (!token.IsCancellationRequested && requestId == _previewRequestId)
                {
                    SetPreviewState(frames[frameIndex]);
                    frameIndex = (frameIndex + 1) % frames.Count;

                    await Task.Delay(frameDelay, token);
                }
            }
            catch (OperationCanceledException)
            {
                // normal cancel
            }
            catch
            {
                SetPreviewState(null);
                _previewCache?.Release();
                _previewCache = null;
            }
            finally
            {
                if (!assignedToPreviewCache)
                {
                    localCache?.Release();
                }

                if (cts != null)
                {
                    if (_previewCts == cts)
                    {
                        _previewCts = null;
                    }
                    cts.Dispose();
                }
            }
        }

        private void SetPreviewState(ImageSource? source, string placeholderText = "Preview Thumbnail")
        {
            CharacterPreviewImage.Source = source;
            PreviewPlaceholderText.Text = placeholderText;
            PreviewPlaceholderText.Visibility = source != null ? Visibility.Collapsed : Visibility.Visible;
        }

        private static bool IsCustomJumpscare(JumpscareModel.Jumpscare? jumpscare)
        {
            if (jumpscare == null) return false;
            return jumpscare.IsCustom
                || (jumpscare.FramePaths is { Count: > 0 })
                || (!string.IsNullOrWhiteSpace(jumpscare.AssetsPath) && Path.IsPathRooted(jumpscare.AssetsPath));
        }

        private void UpdateRemoveCustomButtonState()
        {
            if (JumpscareComboBox.SelectedItem is string selectedName)
            {
                var jumpscare = _jumpscareManager.GetByName(selectedName);
                RemoveCustomJumpscareButton.Visibility = IsCustomJumpscare(jumpscare)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            else
            {
                RemoveCustomJumpscareButton.Visibility = Visibility.Collapsed;
            }
        }

        private void ShowCustomImportStatus(string message, bool isError)
        {
            CustomImportStatusText.Text = message;
            if (isError)
            {
                CustomImportStatusText.Foreground = (TryFindResource("SystemFillColorCriticalBrush") as System.Windows.Media.Brush)
                    ?? System.Windows.Media.Brushes.IndianRed;
            }
            else
            {
                CustomImportStatusText.Foreground = (TryFindResource("TextFillColorSecondaryBrush") as System.Windows.Media.Brush)
                    ?? System.Windows.SystemColors.GrayTextBrush;
            }
            CustomImportStatusText.Visibility = string.IsNullOrWhiteSpace(message)
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void UpdateCustomAudioSummary()
        {
            if (!string.IsNullOrWhiteSpace(_pendingCustomAudioPath))
            {
                CustomAudioSummaryText.Text = $"Audio: {Path.GetFileName(_pendingCustomAudioPath)}";
                ClearCustomAudioButton.Visibility = Visibility.Visible;
            }
            else
            {
                CustomAudioSummaryText.Text = "Audio: None (optional)";
                ClearCustomAudioButton.Visibility = Visibility.Collapsed;
            }
        }
        private static double MapChanceToSliderValue(int chance)
        {
            return chance switch
            {
                >= 874818 => 1,
                >= 599635 => 2,
                >= 349635 => 3,
                >= 174635 => 4,
                _ => 5
            };
        }

        private static int MapSliderValueToChance(double sliderValue)
        {
            return (int)Math.Round(sliderValue) switch
            {
                1 => 1000000,
                2 => Constants.DefaultJumpscareChance,
                3 => 449635,
                4 => 249635,
                5 => 99635,
                _ => Constants.DefaultJumpscareChance
            };
        }

        #endregion

        #region Event Handlers

        private void JumpscareComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoading) return;
            UpdateRemoveCustomButtonState();
            UpdateCharacterPreview();
            SaveSelectedJumpscare();
        }

        private void SelectCustomImagesButton_Click(object sender, RoutedEventArgs e)
        {
            string extensionsPattern = string.Join(";", FrameCache.SupportedImageExtensionList.Select(ext => $"*{ext}"));
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Select Jumpscare Image or Frame Sequence",
                Filter = $"Image Files ({extensionsPattern})|{extensionsPattern}",
                Multiselect = true,
                CheckFileExists = true
            };

            if (dialog.ShowDialog(this) != true || dialog.FileNames.Length == 0)
            {
                return;
            }

            var validFiles = new List<string>();
            var invalidReasons = new List<string>();

            foreach (var file in dialog.FileNames)
            {
                if (FrameCache.TryValidateImageFile(file, out var error))
                {
                    validFiles.Add(Path.GetFullPath(file));
                }
                else if (!string.IsNullOrEmpty(error))
                {
                    invalidReasons.Add(error);
                }
            }

            if (validFiles.Count == 0)
            {
                ShowCustomImportStatus(
                    invalidReasons.Count > 0
                        ? $"No valid images selected. {invalidReasons[0]}"
                        : "No valid image files were selected.",
                    isError: true);
                return;
            }

            int totalValid = validFiles.Count;
            if (validFiles.Count > byte.MaxValue)
            {
                validFiles = validFiles.Take(byte.MaxValue).ToList();
            }

            _pendingCustomFramePaths = validFiles;
            _pendingCustomAssetsPath = validFiles.Count == 1
                ? validFiles[0]
                : (Path.GetDirectoryName(validFiles[0]) ?? validFiles[0]);

            if (string.IsNullOrWhiteSpace(CustomNameTextBox.Text))
            {
                CustomNameTextBox.Text = Path.GetFileNameWithoutExtension(validFiles[0]);
            }

            if (validFiles.Count == 1 && CustomFrameFrequencyTextBox.Text.Trim() == "60")
            {
                CustomFrameFrequencyTextBox.Text = "500";
            }
            else if (validFiles.Count > 1 && CustomFrameFrequencyTextBox.Text.Trim() == "500")
            {
                CustomFrameFrequencyTextBox.Text = "60";
            }

            CustomSourceSummaryText.Text = validFiles.Count == 1
                ? $"1 image: {Path.GetFileName(validFiles[0])}"
                : $"{validFiles.Count} frames selected ({Path.GetFileName(validFiles[0])} .. {Path.GetFileName(validFiles[^1])})";

            var notes = new List<string>();
            if (totalValid > byte.MaxValue)
            {
                notes.Add($"Clamped from {totalValid} to {byte.MaxValue} frames (maximum supported).");
            }
            if (invalidReasons.Count > 0)
            {
                notes.Add($"Skipped {invalidReasons.Count} invalid file(s).");
            }

            ShowCustomImportStatus(string.Join(" ", notes), isError: false);
        }

        private void SelectCustomFolderButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFolderDialog
            {
                Title = "Select Jumpscare Frames Folder"
            };

            if (dialog.ShowDialog(this) != true || string.IsNullOrWhiteSpace(dialog.FolderName))
            {
                return;
            }

            string folderPath = Path.GetFullPath(dialog.FolderName);
            if (!Directory.Exists(folderPath))
            {
                ShowCustomImportStatus("Selected folder does not exist.", isError: true);
                return;
            }

            var candidateFiles = FrameCache.DiscoverImageFilesInDirectory(folderPath);
            var validFiles = new List<string>();
            var invalidReasons = new List<string>();

            foreach (var file in candidateFiles)
            {
                if (FrameCache.TryValidateImageFile(file, out var error))
                {
                    validFiles.Add(Path.GetFullPath(file));
                }
                else if (!string.IsNullOrEmpty(error))
                {
                    invalidReasons.Add(error);
                }
            }

            if (validFiles.Count == 0)
            {
                ShowCustomImportStatus(
                    invalidReasons.Count > 0
                        ? $"Folder contains no valid images. {invalidReasons[0]}"
                        : "No supported image files found in the selected folder.",
                    isError: true);
                return;
            }

            int totalValid = validFiles.Count;
            if (validFiles.Count > byte.MaxValue)
            {
                validFiles = validFiles.Take(byte.MaxValue).ToList();
            }

            _pendingCustomFramePaths = validFiles;
            _pendingCustomAssetsPath = folderPath;

            if (string.IsNullOrWhiteSpace(CustomNameTextBox.Text))
            {
                string folderName = Path.GetFileName(folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (!string.IsNullOrWhiteSpace(folderName))
                {
                    CustomNameTextBox.Text = folderName;
                }
            }

            if (validFiles.Count == 1 && CustomFrameFrequencyTextBox.Text.Trim() == "60")
            {
                CustomFrameFrequencyTextBox.Text = "500";
            }
            else if (validFiles.Count > 1 && CustomFrameFrequencyTextBox.Text.Trim() == "500")
            {
                CustomFrameFrequencyTextBox.Text = "60";
            }

            if (string.IsNullOrWhiteSpace(_pendingCustomAudioPath))
            {
                var screamWav = Path.Combine(folderPath, "scream.wav");
                if (File.Exists(screamWav))
                {
                    _pendingCustomAudioPath = screamWav;
                    UpdateCustomAudioSummary();
                }
                else
                {
                    var anyWav = Directory.EnumerateFiles(folderPath, "*.wav").FirstOrDefault();
                    if (!string.IsNullOrEmpty(anyWav))
                    {
                        _pendingCustomAudioPath = anyWav;
                        UpdateCustomAudioSummary();
                    }
                }
            }

            CustomSourceSummaryText.Text = $"{validFiles.Count} frame(s) in folder '{Path.GetFileName(folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}'";

            var notes = new List<string>();
            if (totalValid > byte.MaxValue)
            {
                notes.Add($"Clamped from {totalValid} to {byte.MaxValue} frames (maximum supported).");
            }
            if (invalidReasons.Count > 0)
            {
                notes.Add($"Skipped {invalidReasons.Count} unreadable image(s).");
            }

            ShowCustomImportStatus(string.Join(" ", notes), isError: false);
        }

        private void SelectCustomAudioButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Select Optional Jumpscare Audio (.wav)",
                Filter = "WAV Audio Files (*.wav)|*.wav",
                Multiselect = false,
                CheckFileExists = true
            };

            if (dialog.ShowDialog(this) != true || string.IsNullOrWhiteSpace(dialog.FileName))
            {
                return;
            }

            string audioFile = Path.GetFullPath(dialog.FileName);
            if (!File.Exists(audioFile))
            {
                ShowCustomImportStatus("Selected audio file does not exist.", isError: true);
                return;
            }

            if (!string.Equals(Path.GetExtension(audioFile), ".wav", StringComparison.OrdinalIgnoreCase))
            {
                ShowCustomImportStatus("Only .wav audio files are supported.", isError: true);
                return;
            }

            var info = new FileInfo(audioFile);
            if (info.Length == 0)
            {
                ShowCustomImportStatus("Selected .wav audio file is empty.", isError: true);
                return;
            }

            _pendingCustomAudioPath = audioFile;
            UpdateCustomAudioSummary();
            ShowCustomImportStatus(string.Empty, isError: false);
        }

        private void ClearCustomAudioButton_Click(object sender, RoutedEventArgs e)
        {
            _pendingCustomAudioPath = null;
            UpdateCustomAudioSummary();
        }

        private void ImportCustomJumpscareButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;

            string customName = CustomNameTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(customName))
            {
                ShowCustomImportStatus("Please enter a name for the custom jumpscare.", isError: true);
                return;
            }

            if (_pendingCustomFramePaths.Count == 0 && string.IsNullOrWhiteSpace(_pendingCustomAssetsPath))
            {
                ShowCustomImportStatus("Please select at least one image or a folder containing images.", isError: true);
                return;
            }

            var verifiedFrames = new List<string>();
            foreach (var path in _pendingCustomFramePaths)
            {
                if (FrameCache.TryValidateImageFile(path, out _))
                {
                    verifiedFrames.Add(path);
                }
            }

            if (verifiedFrames.Count == 0 && Directory.Exists(_pendingCustomAssetsPath))
            {
                foreach (var path in FrameCache.DiscoverImageFilesInDirectory(_pendingCustomAssetsPath))
                {
                    if (FrameCache.TryValidateImageFile(path, out _))
                    {
                        verifiedFrames.Add(path);
                    }
                }
            }

            if (verifiedFrames.Count == 0)
            {
                ShowCustomImportStatus("Selected image file(s) are missing, moved, or invalid.", isError: true);
                return;
            }

            if (verifiedFrames.Count > byte.MaxValue)
            {
                verifiedFrames = verifiedFrames.Take(byte.MaxValue).ToList();
            }

            string? verifiedAudioPath = null;
            if (!string.IsNullOrWhiteSpace(_pendingCustomAudioPath))
            {
                if (!File.Exists(_pendingCustomAudioPath))
                {
                    ShowCustomImportStatus($"Selected audio file is missing or moved: '{Path.GetFileName(_pendingCustomAudioPath)}'.", isError: true);
                    return;
                }
                if (!string.Equals(Path.GetExtension(_pendingCustomAudioPath), ".wav", StringComparison.OrdinalIgnoreCase))
                {
                    ShowCustomImportStatus("Custom audio must be a valid .wav file.", isError: true);
                    return;
                }
                verifiedAudioPath = _pendingCustomAudioPath;
            }

            ushort defaultFrequency = verifiedFrames.Count == 1 ? (ushort)500 : (ushort)60;
            ushort frameFrequency = defaultFrequency;
            if (int.TryParse(CustomFrameFrequencyTextBox.Text.Trim(), out int parsedFreq))
            {
                frameFrequency = (ushort)Math.Clamp(parsedFreq, 10, ushort.MaxValue);
            }
            CustomFrameFrequencyTextBox.Text = frameFrequency.ToString();

            var existing = _jumpscareManager.GetByName(customName);
            if (existing != null && !IsCustomJumpscare(existing))
            {
                ShowCustomImportStatus($"'{customName}' is a built-in jumpscare. Please choose a different name.", isError: true);
                return;
            }

            var customJumpscare = new JumpscareModel.Jumpscare
            {
                Name = existing?.Name ?? customName,
                AssetsPath = !string.IsNullOrWhiteSpace(_pendingCustomAssetsPath)
                    ? _pendingCustomAssetsPath
                    : verifiedFrames[0],
                FrameAmount = (byte)verifiedFrames.Count,
                FrameFrequency = frameFrequency,
                IsCustom = true,
                FramePaths = verifiedFrames,
                AudioPath = verifiedAudioPath
            };

            try
            {
                if (existing != null)
                {
                    _jumpscareManager.Update(customJumpscare);
                }
                else
                {
                    _jumpscareManager.Add(customJumpscare);
                }
            }
            catch (Exception ex)
            {
                ShowCustomImportStatus($"Failed to save custom jumpscare: {ex.Message}", isError: true);
                return;
            }

            _isLoading = true;
            try
            {
                InitializeControls();
                JumpscareComboBox.SelectedItem = customJumpscare.Name;
            }
            finally
            {
                _isLoading = false;
            }

            _userManager.SetSelectedJumpscare(customJumpscare.Name);
            UpdateRemoveCustomButtonState();
            UpdateCharacterPreview();

            _pendingCustomFramePaths = [];
            _pendingCustomAssetsPath = string.Empty;
            _pendingCustomAudioPath = null;
            CustomNameTextBox.Text = string.Empty;
            CustomSourceSummaryText.Text = "No image(s) or folder selected";
            UpdateCustomAudioSummary();

            ShowCustomImportStatus($"Saved custom jumpscare '{customJumpscare.Name}' ({customJumpscare.FrameAmount} frame(s)).", isError: false);
        }

        private void RemoveCustomJumpscareButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            if (JumpscareComboBox.SelectedItem is not string selectedName) return;

            var jumpscare = _jumpscareManager.GetByName(selectedName);
            if (jumpscare == null || !IsCustomJumpscare(jumpscare))
            {
                return;
            }

            try
            {
                _jumpscareManager.Remove(jumpscare.Name);
            }
            catch (Exception ex)
            {
                ShowCustomImportStatus($"Failed to remove '{jumpscare.Name}': {ex.Message}", isError: true);
                return;
            }

            _isLoading = true;
            try
            {
                InitializeControls();
                var fallbackName = _jumpscareManager.GetFirstValidJumpscareName();
                if (!string.IsNullOrEmpty(fallbackName) && JumpscareComboBox.Items.Contains(fallbackName))
                {
                    JumpscareComboBox.SelectedItem = fallbackName;
                }
                else if (JumpscareComboBox.Items.Count > 0)
                {
                    JumpscareComboBox.SelectedIndex = 0;
                }
            }
            finally
            {
                _isLoading = false;
            }

            if (JumpscareComboBox.SelectedItem is string newSelection)
            {
                _userManager.SetSelectedJumpscare(newSelection);
            }

            UpdateRemoveCustomButtonState();
            UpdateCharacterPreview();
            ShowCustomImportStatus($"Removed custom jumpscare '{selectedName}'.", isError: false);
        }

        private void FrequencySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isLoading) return;
            SaveJumpscareChance();
        }

        private void PossibilityTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = string.IsNullOrEmpty(e.Text) || !e.Text.All(char.IsAsciiDigit);
        }

        private void PossibilityTextBox_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (e.DataObject.GetDataPresent(typeof(string)))
            {
                string? pastedText = (e.DataObject.GetData(typeof(string)) as string)?.Trim();
                if (string.IsNullOrEmpty(pastedText) || !pastedText.All(char.IsAsciiDigit))
                {
                    e.CancelCommand();
                }
            }
            else
            {
                e.CancelCommand();
            }
        }

        private void PossibilityTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Space)
            {
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                ApplyPossibilityTextInput();
                PossibilityTextBox.CaretIndex = PossibilityTextBox.Text.Length;
                e.Handled = true;
            }
        }

        private void PossibilityTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            ApplyPossibilityTextInput();
        }

        private void AutostartSwitch_Checked(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            _userManager.SetAutostart(true);
        }

        private void AutostartSwitch_Unchecked(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            _userManager.SetAutostart(false);
        }

        private void HideTrayIconSwitch_Checked(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            _userManager.SetHideTrayIcon(true);
        }

        private void HideTrayIconSwitch_Unchecked(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            _userManager.SetHideTrayIcon(false);
        }

        private void OnHideTrayIconChanged(bool hide)
        {
            Dispatcher.InvokeAsync(() =>
            {
                _isLoading = true;
                try
                {
                    HideTrayIconSwitch.IsChecked = hide;
                }
                finally
                {
                    _isLoading = false;
                }
            });
        }

        private async void TestJumpscareButton_Click(object sender, RoutedEventArgs e)
        {
			if(_isLoading) return;
            if (_loop != null)
            {
                TestJumpscareButton.IsEnabled = false;
                JumpscareComboBox.IsEnabled = false;
                try
                {
                    await _loop.Trigger();
                    await Task.Delay(500);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error triggering test jumpscare: {ex}");
                }
                finally
                {
                    TestJumpscareButton.IsEnabled = true;
                    JumpscareComboBox.IsEnabled = true;
                }
            }
        }

        #endregion

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            _userManager.HideTrayIconChanged -= OnHideTrayIconChanged;
            try
            {
                _previewCts?.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
            _previewCts = null;
            _previewCache?.Release();
            _previewCache = null;
        }
    }
}