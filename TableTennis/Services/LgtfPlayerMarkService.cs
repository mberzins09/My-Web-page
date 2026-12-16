using Microsoft.EntityFrameworkCore;

namespace MartinsWeb.TableTennis.Services
{
    /// <summary>
    /// The logged-in user's followed players (friends) and the player he is himself, for highlighting on the
    /// LGTF ranking and tournament pages. Guests get <see cref="TtMarks.Empty"/> and can't change anything.
    /// </summary>
    public class LgtfPlayerMarkService(AppDbContext db, UserContextService user)
    {
        private TtMarks? _cached;
        private int? _cachedFor;

        public async Task<bool> IsLoggedInAsync() => await user.GetUserIdAsync() != null;

        public async Task<TtMarks> GetAsync()
        {
            if (await user.GetUserIdAsync() is not int userId) return TtMarks.Empty;
            if (_cached != null && _cachedFor == userId) return _cached;

            var rows = await db.LgtfPlayerMarks.AsNoTracking().Where(m => m.UserId == userId).ToListAsync();
            _cachedFor = userId;
            return _cached = new TtMarks(rows);
        }

        /// <summary>Follows / unfollows a player as a friend. Marking yourself as a friend does nothing.</summary>
        public async Task<TtMarks> ToggleFriendAsync(int playerId)
        {
            if (await user.GetUserIdAsync() is not int userId) return TtMarks.Empty;

            var row = await db.LgtfPlayerMarks.FirstOrDefaultAsync(m => m.UserId == userId && m.PlayerId == playerId);
            if (row == null)
                db.LgtfPlayerMarks.Add(new LgtfPlayerMark { UserId = userId, PlayerId = playerId, Kind = TtMark.Friend });
            else if (row.Kind == TtMark.Friend)
                db.LgtfPlayerMarks.Remove(row);

            return await SaveAsync();
        }

        /// <summary>Marks the player as the user himself (only one); again on the same player clears it.</summary>
        public async Task<TtMarks> ToggleMeAsync(int playerId)
        {
            if (await user.GetUserIdAsync() is not int userId) return TtMarks.Empty;

            var rows = await db.LgtfPlayerMarks.Where(m => m.UserId == userId && (m.Kind == TtMark.Me || m.PlayerId == playerId)).ToListAsync();
            var current = rows.FirstOrDefault(m => m.PlayerId == playerId);
            bool wasMe = current?.Kind == TtMark.Me;

            db.LgtfPlayerMarks.RemoveRange(rows.Where(m => m.Kind == TtMark.Me && m.PlayerId != playerId));
            if (wasMe)
                db.LgtfPlayerMarks.Remove(current!);
            else if (current != null)
                current.Kind = TtMark.Me;   // a friend becomes "me"
            else
                db.LgtfPlayerMarks.Add(new LgtfPlayerMark { UserId = userId, PlayerId = playerId, Kind = TtMark.Me });

            return await SaveAsync();
        }

        private async Task<TtMarks> SaveAsync()
        {
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            _cached = null;
            return await GetAsync();
        }
    }
}
