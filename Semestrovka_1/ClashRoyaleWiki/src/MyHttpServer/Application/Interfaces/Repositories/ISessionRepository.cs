using MyHttpServer.Domain.Models.Entities;

namespace MyHttpServer.Application.Interfaces.Repositories;

public interface ISessionRepository
{
    Task<UserSessionEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task AddAsync(UserSessionEntity session, CancellationToken cancellationToken = default);
    Task DeleteByIdAsync(int id, CancellationToken cancellationToken = default);
    Task DeleteExpiredAsync(CancellationToken cancellationToken = default);
}