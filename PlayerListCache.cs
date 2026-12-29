using Photon.Pun;
using Photon.Realtime;

namespace GtDatabaseChecker
{
    /// <summary>
    /// Snapshot of PhotonNetwork.PlayerList. PUN rebuilds and sorts the player
    /// array on every property read; this cache only rebuilds when the room
    /// changes, the player count changes, or a Photon callback invalidates it.
    /// </summary>
    internal static class PlayerListCache
    {
        static Player[] _players = System.Array.Empty<Player>();
        static Room? _room;
        static int _count = -1;

        public static void Invalidate()
        {
            _room = null;
            _count = -1;
            _players = System.Array.Empty<Player>();
        }

        public static Player[] GetPlayers()
        {
            var room = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom : null;
            if (room == null)
            {
                if (_room != null)
                {
                    Invalidate();
                }
                return _players;
            }

            var playerCount = room.Players != null ? room.Players.Count : 0;
            if (!ReferenceEquals(room, _room) || playerCount != _count)
            {
                _room = room;
                _count = playerCount;
                _players = PhotonNetwork.PlayerList ?? System.Array.Empty<Player>();
            }

            return _players;
        }
    }
}
