using Microsoft.EntityFrameworkCore;

namespace Guardian.Api.Common.Persistence;

// Entities are added per phase (docs/04-dev-plan.md).
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options);
