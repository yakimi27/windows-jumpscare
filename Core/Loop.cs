using System.Diagnostics;

namespace Core
{
    public class Loop
    {
        public const int DefaultPossibility = Constants.DefaultJumpscareChance;
        private readonly Random _random = new Random();
        private volatile bool _running;
        private volatile int _possibility;
        private CancellationTokenSource? _cts;

        public event Func<Task>? OnTriggered;

        public int JumpscareChance
        {
            get => _possibility;
            set => UpdatePossibility(value);
        }

        public void UpdatePossibility(int newPossibility)
        {
            if (newPossibility <= 0)
            {
                newPossibility = DefaultPossibility;
            }
            _possibility = newPossibility;
        }

        public async Task StartAsync(int possibility, CancellationToken cancellationToken = default)
        {
            if (possibility <= 0)
            {
                possibility = DefaultPossibility;
            }
            _possibility = possibility;

            Stop();
            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _cts = cts;
            var token = cts.Token;
            _running = true;

            try
            {
                while (_running && !token.IsCancellationRequested)
                {
                    int currentPossibility = _possibility;
                    if (currentPossibility <= 0)
                    {
                        currentPossibility = DefaultPossibility;
                    }

                    if (_random.Next(currentPossibility) == 0)
                    {
                        try
                        {
                            await Trigger();
                        }
                        catch (Exception ex)
                        {
                            Trace.TraceError($"Error triggering jumpscare: {ex}");
                            Debug.WriteLine($"Error triggering jumpscare: {ex}");
                        }
                    }

                    try
                    {
                        await Task.Delay(3000, token);
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        break;
                    }
                }
            }
            finally
            {
                if (ReferenceEquals(_cts, cts))
                {
                    _running = false;
                    _cts = null;
                }
                cts.Dispose();
            }
        }

        public void Stop()
        {
            _running = false;
            var cts = Interlocked.Exchange(ref _cts, null);
            if (cts != null)
            {
                try
                {
                    cts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                }
            }
        }

        public async Task Trigger()
        {
            var handler = OnTriggered;
            if (handler is null)
            {
                return;
            }

            var delegates = handler.GetInvocationList();
            var tasks = new Task[delegates.Length];
            for (int i = 0; i < delegates.Length; i++)
            {
                tasks[i] = ((Func<Task>)delegates[i])() ?? Task.CompletedTask;
            }
            await Task.WhenAll(tasks);
        }
    }
}
