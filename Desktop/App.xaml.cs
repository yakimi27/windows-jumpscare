using Core;
using Core.Interfaces;
using Core.Managers;
using Core.Services;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Desktop.Views;


namespace Desktop
{
    public partial class App : System.Windows.Application
    {
        private IConfigService _configService = null!;
        private IUserManager _userManager = null!;
        private IJumpscareManager _jumpscareManager = null!;
        private Loop _loop = new Loop();
        private NotifyIcon? _trayIcon;
        private System.Windows.Controls.ContextMenu? _trayContextMenu;
        private HwndSource? _trayMessageSink;
        private JumpscareWindow? _jumpscareWindow;
        private SettingsWindow? _settingsWindow;
        private ushort _frameFrequency;
        private readonly SemaphoreSlim _loadLock = new SemaphoreSlim(1, 1);
        private CancellationTokenSource? _loopCts;

        private const string SingleInstanceMutexName = @"Local\yakimi27.WindowsJumpscare.SingleInstanceMutex";
        private const string SingleInstanceEventName = @"Local\yakimi27.WindowsJumpscare.ShowSettingsEvent";
        private Mutex? _singleInstanceMutex;
        private bool _ownsSingleInstanceMutex;
        private EventWaitHandle? _showSettingsEvent;
        private RegisteredWaitHandle? _registeredWaitHandle;

#if DEBUG
        private HwndSource? _hotkeyHwndSource;
        private const int DebugHotkeyId = 9001;
        private const int WmHotkey = 0x0312;
        private const uint ModControl = 0x0002;
        private const uint ModShift = 0x0004;
        private const uint ModNoRepeat = 0x4000;
        private const uint VkJ = 0x4A;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
#endif

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr handle, IntPtr minSize, IntPtr maxSize);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private void TrimWorkingSet()
        {
            SetProcessWorkingSetSize(
                System.Diagnostics.Process.GetCurrentProcess().Handle,
                (IntPtr)(-1),
                (IntPtr)(-1));
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnCurrentDomainUnhandledException;

            base.OnStartup(e);

            try
            {
                bool createdNew;
                try
                {
                    _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
                    _ownsSingleInstanceMutex = createdNew;
                }
                catch (AbandonedMutexException)
                {
                    createdNew = true;
                    _ownsSingleInstanceMutex = true;
                }

                if (!createdNew)
                {
                    SignalExistingInstance();
                    Shutdown(0);
                    return;
                }

                StartSingleInstanceListener();

                _configService = new ConfigService();
                _userManager = new UserManager(_configService);
                _jumpscareManager = new JumpscareManager(_configService);

                System.Drawing.Icon? trayIconImage = null;
                try
                {
                    using var iconStream = GetResourceStream(
                        new Uri("pack://application:,,,/windowsJumpscare.ico")
                    )?.Stream;
                    if (iconStream != null)
                    {
                        trayIconImage = new System.Drawing.Icon(iconStream);
                    }
                }
                catch (Exception ex)
                {
                    LogException("Failed to load tray icon resource", ex);
                }

                _trayIcon = new NotifyIcon
                {
                    Icon = trayIconImage,
                    Visible = !_userManager.IsTrayIconHidden(),
                    Text = "Windows Jumpscare"
                };

                _trayIcon.MouseUp += OnTrayIconMouseUp;
                _trayIcon.DoubleClick += (s, args) => ShowMainWindow();

                var currentJumpscare = _userManager.GetSelectedJumpscare();
                if (_jumpscareManager.GetByName(currentJumpscare) == null)
                {
                    var fallback = _jumpscareManager.GetFirstValidJumpscare();
                    if (fallback != null)
                    {
                        _userManager.SetSelectedJumpscare(fallback.Name);
                    }
                }

                _userManager.JumpscareChanged += OnJumpscareChanged;
                _userManager.JumpscareChanceChanged += OnJumpscareChanceChanged;
                _userManager.HideTrayIconChanged += OnHideTrayIconChanged;

                try
                {
                    await LoadJumpscareAsync(_userManager.GetSelectedJumpscare());
                }
                catch (Exception ex)
                {
                    LogException("Failed to load initial jumpscare during startup", ex);
                }

                _loop.OnTriggered += () =>
                {
                    return Dispatcher.InvokeAsync(async () =>
                    {
                        await _loadLock.WaitAsync();
                        try
                        {
                            var primaryWindow = Volatile.Read(ref _jumpscareWindow);
                            if (primaryWindow != null && !primaryWindow.IsPlaying && !primaryWindow.IsClosed)
                            {
                                var cursorScreen = System.Windows.Forms.Screen.FromPoint(
                                    System.Windows.Forms.Cursor.Position);
                                var allScreens = System.Windows.Forms.Screen.AllScreens;

                                primaryWindow.PositionOnScreen(cursorScreen);

                                var extraWindows = new List<JumpscareWindow>();
                                bool matchedCursorScreen = false;
                                foreach (var screen in allScreens)
                                {
                                    if (!matchedCursorScreen && string.Equals(
                                            screen.DeviceName,
                                            cursorScreen.DeviceName,
                                            StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchedCursorScreen = true;
                                        continue;
                                    }

                                    var overlay = new JumpscareWindow(
                                        primaryWindow.Cache,
                                        primaryWindow.AssetsPath,
                                        playAudio: false);
                                    await overlay.PreloadAsync();
                                    overlay.PositionOnScreen(screen);
                                    extraWindows.Add(overlay);
                                }

                                var allWindows = new List<JumpscareWindow>(1 + extraWindows.Count)
                                {
                                    primaryWindow
                                };
                                allWindows.AddRange(extraWindows);

                                var activeWindows = new List<JumpscareWindow>(allWindows.Count);
                                foreach (var window in allWindows)
                                {
                                    if (window.IsClosed) continue;

                                    try
                                    {
                                        window.Show();
                                        activeWindows.Add(window);
                                    }
                                    catch (InvalidOperationException)
                                    {
                                        // Window may have already closed
                                    }
                                }

                                try
                                {
                                    if (activeWindows.Count > 0)
                                    {
                                        await Task.WhenAll(activeWindows.Select(w => w.PlayAndHide(_frameFrequency)));
                                    }
                                }
                                finally
                                {
                                    try
                                    {
                                        if (!primaryWindow.IsClosed)
                                        {
                                            primaryWindow.Hide();
                                        }
                                    }
                                    catch (InvalidOperationException)
                                    {
                                        // Window may have already closed
                                    }

                                    foreach (var overlay in extraWindows)
                                    {
                                        try
                                        {
                                            if (!overlay.IsClosed)
                                            {
                                                overlay.Close();
                                            }
                                        }
                                        catch (InvalidOperationException)
                                        {
                                            // Window may have already closed
                                        }
                                    }
                                }

                                GC.Collect();
                                GC.WaitForPendingFinalizers();
                                TrimWorkingSet();
                            }
                        }
                        finally
                        {
                            _loadLock.Release();
                        }
                    }).Task.Unwrap();
                };

                _loopCts = new CancellationTokenSource();
                _ = _loop.StartAsync(_userManager.GetJumpscareChance(), _loopCts.Token);

#if DEBUG
                RegisterDebugHotkey();
#endif
            }
            catch (Exception ex)
            {
                LogException("Fatal error during application startup", ex);
                System.Windows.MessageBox.Show(
                    $"Windows Jumpscare encountered a fatal startup error:\n\n{ex.Message}",
                    "Windows Jumpscare - Startup Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                Shutdown(1);
            }
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            LogException("Unhandled dispatcher exception", e.Exception);
            e.Handled = true;
        }

        private void OnCurrentDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                LogException("Unhandled AppDomain exception", ex);
            }
            else
            {
                Trace.TraceError($"Unhandled AppDomain non-Exception object: {e.ExceptionObject}");
                Debug.WriteLine($"Unhandled AppDomain non-Exception object: {e.ExceptionObject}");
            }
        }

        private static void LogException(string context, Exception ex)
        {
            Trace.TraceError($"{context}: {ex}");
            Debug.WriteLine($"{context}: {ex}");
        }

        private async void OnJumpscareChanged(string jumpscareName)
        {
            try
            {
                await LoadJumpscareAsync(jumpscareName);
            }
            catch (Exception ex)
            {
                LogException($"Failed to load jumpscare '{jumpscareName}'", ex);
            }
        }

        private void OnJumpscareChanceChanged(int chance)
        {
            _loop.UpdatePossibility(chance);
        }

        private void OnHideTrayIconChanged(bool hide)
        {
            Dispatcher.InvokeAsync(() =>
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = !hide;
                }
            });
        }

        private void StartSingleInstanceListener()
        {
            try
            {
                _showSettingsEvent = new EventWaitHandle(false, EventResetMode.AutoReset, SingleInstanceEventName);
                _registeredWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                    _showSettingsEvent,
                    (state, timedOut) =>
                    {
                        if (!timedOut)
                        {
                            Dispatcher.InvokeAsync(ShowMainWindow);
                        }
                    },
                    null,
                    Timeout.Infinite,
                    executeOnlyOnce: false);
            }
            catch (Exception ex)
            {
                LogException("Failed to start single-instance IPC listener", ex);
            }
        }

        private static void SignalExistingInstance()
        {
            try
            {
                using var existingEvent = EventWaitHandle.OpenExisting(SingleInstanceEventName);
                existingEvent.Set();
            }
            catch (Exception ex)
            {
                LogException("Failed to signal existing application instance", ex);
            }
        }

        private async Task LoadJumpscareAsync(string jumpscareName)
        {
            await _loadLock.WaitAsync();
            try
            {
                var selectedJumpscare = _jumpscareManager.GetByName(jumpscareName)
                    ?? _jumpscareManager.GetFirstValidJumpscare();
                if (selectedJumpscare == null) return;

                var oldWindow = Interlocked.Exchange(ref _jumpscareWindow, null);
                if (oldWindow != null)
                {
                    if (oldWindow.IsPlaying)
                    {
                        await oldWindow.WaitForPlaybackAsync();
                    }

                    if (!oldWindow.IsClosed)
                    {
                        try
                        {
                            oldWindow.Close();
                        }
                        catch (InvalidOperationException)
                        {
                            // Window may have already closed
                        }
                    }
                }

                FrameCache frameCache = new FrameCache(
                    selectedJumpscare,
                    decodeWidth: 600);

                var newWindow = new JumpscareWindow(
                    frameCache,
                    selectedJumpscare.AssetsPath,
                    playAudio: true,
                    customAudioPath: selectedJumpscare.AudioPath);
                _frameFrequency = selectedJumpscare.FrameFrequency;

                await newWindow.PreloadAsync();
                Interlocked.Exchange(ref _jumpscareWindow, newWindow);

                GC.Collect();
                GC.WaitForPendingFinalizers();
                TrimWorkingSet();
            }
            finally
            {
                _loadLock.Release();
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _loop.Stop();
            if (_loopCts != null)
            {
                _loopCts.Cancel();
                _loopCts.Dispose();
                _loopCts = null;
            }

            DispatcherUnhandledException -= OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException -= OnCurrentDomainUnhandledException;

            base.OnExit(e);
#if DEBUG
            UnregisterDebugHotkey();
#endif
            if (_trayContextMenu != null)
            {
                _trayContextMenu.IsOpen = false;
                _trayContextMenu = null;
            }
            if (_trayMessageSink != null)
            {
                _trayMessageSink.RemoveHook(TraySinkWndProc);
                _trayMessageSink.Dispose();
                _trayMessageSink = null;
            }
            _trayIcon?.Dispose();

            if (_registeredWaitHandle != null && _showSettingsEvent != null)
            {
                _registeredWaitHandle.Unregister(_showSettingsEvent);
                _registeredWaitHandle = null;
            }
            _showSettingsEvent?.Dispose();
            _showSettingsEvent = null;

            if (_singleInstanceMutex != null)
            {
                if (_ownsSingleInstanceMutex)
                {
                    try
                    {
                        _singleInstanceMutex.ReleaseMutex();
                    }
                    catch (ApplicationException)
                    {
                    }
                    _ownsSingleInstanceMutex = false;
                }
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }
        }

#if DEBUG
        private void RegisterDebugHotkey()
        {
            var parameters = new HwndSourceParameters("WindowsJumpscareDebugHotkeySink")
            {
                Width = 0,
                Height = 0,
                WindowStyle = 0
            };

            _hotkeyHwndSource = new HwndSource(parameters);
            _hotkeyHwndSource.AddHook(HotkeyWndProc);

            if (!RegisterHotKey(_hotkeyHwndSource.Handle, DebugHotkeyId, ModControl | ModShift | ModNoRepeat, VkJ))
            {
                System.Diagnostics.Debug.WriteLine($"Failed to register debug hotkey Ctrl+Shift+J (Win32 error: {Marshal.GetLastWin32Error()})");
            }
        }

        private void UnregisterDebugHotkey()
        {
            if (_hotkeyHwndSource != null)
            {
                UnregisterHotKey(_hotkeyHwndSource.Handle, DebugHotkeyId);
                _hotkeyHwndSource.RemoveHook(HotkeyWndProc);
                _hotkeyHwndSource.Dispose();
                _hotkeyHwndSource = null;
            }
        }

        private IntPtr HotkeyWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WmHotkey && wParam.ToInt32() == DebugHotkeyId)
            {
                handled = true;
                _ = TriggerFromDebugHotkeyAsync();
            }
            return IntPtr.Zero;
        }

        private async Task TriggerFromDebugHotkeyAsync()
        {
            try
            {
                await _loop.Trigger();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error triggering jumpscare from debug hotkey: {ex}");
            }
        }
#endif

        private const int WmActivate = 0x0006;
        private const int WaInactive = 0;

        private void OnTrayIconMouseUp(object? sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button == System.Windows.Forms.MouseButtons.Right)
            {
                Dispatcher.InvokeAsync(ShowTrayContextMenu);
            }
        }

        private void ShowTrayContextMenu()
        {
            if (_trayMessageSink == null)
            {
                _trayMessageSink = new HwndSource(new HwndSourceParameters("WindowsJumpscareTraySink")
                {
                    Width = 0,
                    Height = 0,
                    WindowStyle = 0
                });
                _trayMessageSink.AddHook(TraySinkWndProc);
            }

            _trayContextMenu ??= CreateTrayContextMenu();

            _trayContextMenu.IsOpen = false;
            SetForegroundWindow(_trayMessageSink.Handle);
            _trayContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            _trayContextMenu.StaysOpen = true;
            _trayContextMenu.IsOpen = true;
        }

        private IntPtr TraySinkWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WmActivate && ((int)wParam & 0xFFFF) == WaInactive)
            {
                if (_trayContextMenu is { IsOpen: true })
                {
                    _trayContextMenu.IsOpen = false;
                }
            }
            return IntPtr.Zero;
        }

        private System.Windows.Controls.ContextMenu CreateTrayContextMenu()
        {
            var menu = new System.Windows.Controls.ContextMenu
            {
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable, Segoe UI"),
                FontSize = 13
            };

            var showItem = new System.Windows.Controls.MenuItem
            {
                Header = "Show settings",
                FontWeight = FontWeights.SemiBold,
                Icon = CreateMenuIcon("\uE713")
            };
            showItem.Click += (s, args) => ShowMainWindow();

            var triggerItem = new System.Windows.Controls.MenuItem
            {
                Header = "Trigger jumpscare",
                Icon = CreateMenuIcon("\uE945")
            };
            triggerItem.Click += async (s, args) =>
            {
                try
                {
                    await _loop.Trigger();
                }
                catch (Exception ex)
                {
                    LogException("Error triggering jumpscare from tray", ex);
                }
            };

            var hideTrayItem = new System.Windows.Controls.MenuItem
            {
                Header = "Hide tray icon",
                Icon = CreateMenuIcon("\uED1A")
            };
            hideTrayItem.Click += (s, args) => _userManager.SetHideTrayIcon(true);

            var exitItem = new System.Windows.Controls.MenuItem
            {
                Header = "Exit",
                Icon = CreateMenuIcon("\uE7E8")
            };
            exitItem.Click += (s, args) => Shutdown();

            menu.Items.Add(showItem);
            menu.Items.Add(triggerItem);
            menu.Items.Add(hideTrayItem);
            menu.Items.Add(new System.Windows.Controls.Separator());
            menu.Items.Add(exitItem);

            return menu;
        }

        private static System.Windows.Controls.TextBlock CreateMenuIcon(string glyph)
        {
            return new System.Windows.Controls.TextBlock
            {
                Text = glyph,
                FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            };
        }

        private void ShowMainWindow()
        {
            if (_settingsWindow == null)
            {
                _settingsWindow = new SettingsWindow(_configService, _userManager, _jumpscareManager, _loop);
                _settingsWindow.Closed += (s, e) =>
                {
                    _settingsWindow = null;
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    TrimWorkingSet();
                };
            }
            _settingsWindow.Show();
            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }
            _settingsWindow.Activate();
        }
    }
}
