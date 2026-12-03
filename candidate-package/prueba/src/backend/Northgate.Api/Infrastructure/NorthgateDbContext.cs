using Microsoft.EntityFrameworkCore;

namespace Northgate.Api.Infrastructure;

public class NorthgateDbContext(DbContextOptions<NorthgateDbContext> options) : DbContext(options)
{
}
