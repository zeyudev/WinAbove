using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

internal static class InputHookThread
{
    private static readonly HookLoop Loop = new();

    public static bool IsOnThread => Loop.IsOnThread;

    public static void Invoke(Action action) => Loop.Invoke(action);

    /// <summary>在钩子线程上执行动作，已在钩子线程则直接执行。</summary>
    public static void Run(Action action)
    {
        if (IsOnThread)
        {
            action();
        }
        else
        {
            Invoke(action);
        }
    }

    private sealed class HookLoop
    {
        private const uint WmInvoke = 0x8000 + 1;

        private readonly ManualResetEventSlim _ready = new(false);
        private readonly Thread _thread;
        private uint _threadId;

        public HookLoop()
        {
            _thread = new Thread(Run)
            {
                IsBackground = true,
                Name = "WinAbove.InputHooks",
            };
            _thread.Start();
            _ready.Wait();
        }

        public bool IsOnThread => Thread.CurrentThread == _thread;

        public void Invoke(Action action)
        {
            using ManualResetEventSlim done = new(false);
            Exception? failure = null;
            Post(() =>
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    done.Set();
                }
            });

            done.Wait();
            if (failure is not null)
            {
                throw failure;
            }
        }

        private void Post(Action action)
        {
            GCHandle handle = GCHandle.Alloc(action);
            if (!User32.PostThreadMessage(_threadId, WmInvoke, GCHandle.ToIntPtr(handle), 0))
            {
                handle.Free();
                throw new InvalidOperationException("无法向钩子线程投递消息。");
            }
        }

        private void Run()
        {
            _threadId = User32.GetCurrentThreadId();
            _ready.Set();

            while (User32.GetMessage(out MSG message, 0, 0, 0) > 0)
            {
                if (message.message == WmInvoke)
                {
                    GCHandle handle = GCHandle.FromIntPtr(message.wParam);
                    try
                    {
                        ((Action)handle.Target!).Invoke();
                    }
                    catch
                    {
                        // 钩子线程必须保持存活，异常不能冲出消息循环。
                    }
                    finally
                    {
                        handle.Free();
                    }

                    continue;
                }

                User32.TranslateMessage(ref message);
                User32.DispatchMessage(ref message);
            }
        }
    }
}
