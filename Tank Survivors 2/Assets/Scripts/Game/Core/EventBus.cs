using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// Типизированная шина событий на структурах без боксинга.
    /// </summary>
    public static class EventBus
    {
        private interface IChannel { void Clear(); }

        private sealed class Channel<T> : IChannel where T : struct
        {
            public readonly List<Action<T>> Listeners = new List<Action<T>>(16);
            public void Clear() => Listeners.Clear();
        }

        private static readonly Dictionary<Type, IChannel> Channels = new Dictionary<Type, IChannel>(32);

        public static void Subscribe<T>(Action<T> listener) where T : struct
        {
            if (listener == null) return;
            var ch = GetOrCreate<T>();
            if (!ch.Listeners.Contains(listener))
                ch.Listeners.Add(listener);
        }

        public static void Unsubscribe<T>(Action<T> listener) where T : struct
        {
            if (listener == null) return;
            if (Channels.TryGetValue(typeof(T), out var raw))
            {
                var ch = (Channel<T>)raw;
                ch.Listeners.Remove(listener);
            }
        }

        public static void Publish<T>(in T evt) where T : struct
        {
            if (!Channels.TryGetValue(typeof(T), out var raw)) return;
            var ch = (Channel<T>)raw;
            for (int i = ch.Listeners.Count - 1; i >= 0; i--)
            {
                ch.Listeners[i]?.Invoke(evt);
            }
        }

        public static void ClearAll()
        {
            foreach (var kv in Channels) kv.Value.Clear();
            Channels.Clear();
        }

        private static Channel<T> GetOrCreate<T>() where T : struct
        {
            Type t = typeof(T);
            if (!Channels.TryGetValue(t, out var raw))
            {
                var ch = new Channel<T>();
                Channels[t] = ch;
                return ch;
            }
            return (Channel<T>)raw;
        }
    }
}
