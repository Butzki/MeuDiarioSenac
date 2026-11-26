using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

public class MeuDiarioSENACContext : DbContext
{
    public DbSet<Registro> Registros {get; set;}
    public DbSet<Usuario> Usuarios {get; set;}

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        var config = new ConfigurationBuilder()
            .AddUserSecrets<MeuDiarioSENACContext>()
            .AddEnvironmentVariables()
            .Build();

        var connectionString = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "Connection string 'ConnectionStrings:Default' não configurada. " +
                "Em desenvolvimento, configure via 'dotnet user-secrets'. " +
                "Em produção, defina a variável de ambiente ConnectionStrings__Default.");

        optionsBuilder.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString),
            mysql => mysql.EnableRetryOnFailure());
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Usuario>()
            .HasMany(u => u.Registros)
            .WithOne(r => r.Usuario)
            .HasForeignKey(r => r.UsuarioId);
    }

}
