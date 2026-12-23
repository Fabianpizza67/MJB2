using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace CityGame.Server
{
    /// <summary>
    /// Lets the web threads of the admin API ask the game thread for something and wait for the answer. The game thread calls
    /// <see cref="RunWaiting"/> every frame. When the game does not answer in time the caller gets a TimeoutException.
    /// </summary>
    public sealed class MainThreadCalls
    {
        private const int TimeoutMs = 15000;
        private readonly ConcurrentQueue<Action> waiting = new ConcurrentQueue<Action>();

        /// <summary>Web thread. Errors of the work come out here.</summary>
        public T Ask<T>(Func<Task<T>> work)
        {
            TaskCompletionSource<T> answer = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            waiting.Enqueue(() => Start(work, answer));
            if (Task.WaitAny(new Task[] { answer.Task }, TimeoutMs) < 0)
            {
                throw new TimeoutException("The game did not answer in time.");
            }
            return answer.Task.GetAwaiter().GetResult();
        }

        public T Ask<T>(Func<T> work)
        {
            return Ask(() => Task.FromResult(work()));
        }

        /// <summary>Game thread.</summary>
        public void RunWaiting()
        {
            while (waiting.TryDequeue(out Action next))
            {
                next();
            }
        }

        private static async void Start<T>(Func<Task<T>> work, TaskCompletionSource<T> answer)
        {
            try
            {
                answer.TrySetResult(await work());
            }
            catch (Exception e)
            {
                answer.TrySetException(e);
            }
        }
    }
}
