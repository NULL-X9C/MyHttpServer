using MyHttpServer.Application.Interfaces.Repositories;
using MyHttpServer.Domain.Models.Entities;
using MyHttpServer.ORM;

namespace MyHttpServer.Infrastructure.Repositories;

public class SessionRepository : ISessionRepository
{
    private const string SessionsTable = "user_sessions";

    private readonly IOrmContext _orm;

    public SessionRepository(IOrmContext orm)
    {
        ArgumentNullException.ThrowIfNull(orm);
        _orm = orm;
    }

    public async Task<UserSessionEntity?> GetByTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
            return null;

        IReadOnlyList<UserSessionEntity> sessions =
            await _orm.GetAllAsync<UserSessionEntity>(SessionsTable, cancellationToken);

        return sessions.FirstOrDefault(s =>
            s.TokenHash.Equals(tokenHash, StringComparison.OrdinalIgnoreCase));
    }

    public async Task AddAsync(UserSessionEntity session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        await _orm.InsertAsync(SessionsTable, session, cancellationToken);
    }

    public async Task DeleteByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        if (id <= 0)
            return;

        await _orm.DeleteAsync(SessionsTable, id, cancellationToken);
    }

    public async Task DeleteExpiredAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<UserSessionEntity> sessions =
            await _orm.GetAllAsync<UserSessionEntity>(SessionsTable, cancellationToken);

        DateTime nowUtc = DateTime.UtcNow;
        foreach (UserSessionEntity session in sessions)
        {
            if (session.ExpiresAt <= nowUtc)
            {
                await _orm.DeleteAsync(SessionsTable, session.Id, cancellationToken);
            }
        }
    }
}