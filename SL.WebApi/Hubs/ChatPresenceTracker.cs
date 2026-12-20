using System.Collections.Concurrent;

namespace SL.WebApi.Hubs
{
    public interface IChatPresenceTracker
    {
        void AddConnection(string userId, string connectionId);
        void RemoveConnection(string userId, string connectionId);
        bool IsUserOnline(string userId);
        int GetConnectionCount(string userId);
    }

    public sealed class InMemoryChatPresenceTracker : IChatPresenceTracker
    {
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _connections = new(StringComparer.Ordinal);

        public void AddConnection(string userId, string connectionId)
        {
            var set = _connections.GetOrAdd(userId, _ => new ConcurrentDictionary<string, byte>(StringComparer.Ordinal));
            set[connectionId] = 0;
        }

        public void RemoveConnection(string userId, string connectionId)
        {
            if (_connections.TryGetValue(userId, out var set))
            {
                set.TryRemove(connectionId, out _);
                if (set.IsEmpty)
                {
                    _connections.TryRemove(userId, out _);
                }
            }
        }

        public bool IsUserOnline(string userId)
        {
            return _connections.TryGetValue(userId, out var set) && !set.IsEmpty;
        }

        public int GetConnectionCount(string userId)
        {
            return _connections.TryGetValue(userId, out var set) ? set.Count : 0;
        }
    }
}
