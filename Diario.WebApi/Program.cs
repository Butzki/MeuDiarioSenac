using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var jwtSettings = builder.Configuration.GetSection("JWTSettings");
var chaveSecreta = jwtSettings["SecretKey"]
    ?? throw new InvalidOperationException(
        "Chave 'JWTSettings:SecretKey' não configurada. " +
        "Em desenvolvimento, configure via 'dotnet user-secrets'. " +
        "Em produção, defina a variável de ambiente JWTSettings__SecretKey.");
var chaveSecretaBytes = Encoding.ASCII.GetBytes(chaveSecreta);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings["Issuer"],
            ValidateAudience = true,
            ValidAudience = jwtSettings["Audience"],
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(chaveSecretaBytes)
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("usuarios", context => RateLimitPartition.GetTokenBucketLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = 5,
            TokensPerPeriod = 1,
            ReplenishmentPeriod = TimeSpan.FromSeconds(10)
        }));
});

var app = builder.Build();

// --- Middleware de tratamento de exceções ---
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (ArgumentException ex)
    {
        context.Response.StatusCode = 400;
        await context.Response.WriteAsJsonAsync(new { erro = ex.Message });
    }
    catch (Exception)
    {
        context.Response.StatusCode = 500;
        await context.Response.WriteAsJsonAsync(new { erro = "Ocorreu um erro interno." });
    }
});

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var usuariosGroup = app.MapGroup("/usuarios").RequireRateLimiting("usuarios");

usuariosGroup.MapPost("/registrar", ([FromBody] UsuarioDto usuario) =>
{
    new UsuarioService().RegistrarUsuario(usuario.Nome, usuario.Senha);
    return Results.Ok("Usuário registrado com sucesso!");
});

usuariosGroup.MapPost("/login", ([FromBody] UsuarioDto usuario) =>
{
    var usuarioAutenticado = new UsuarioService().AutenticarUsuario(usuario.Nome, usuario.Senha);
    var token = new TokenService(builder.Configuration).GerarToken(usuarioAutenticado);
    return Results.Ok(new { token });
});

var registrosGroup = app.MapGroup("/registros").RequireAuthorization();

int ObterUsuarioId(ClaimsPrincipal user) => int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)!.Value);

RegistroResponseDto ParaResposta(Registro registro) => new(registro.Id, registro.Titulo, registro.Data, registro.Conteudo);

registrosGroup.MapGet("/", (ClaimsPrincipal user) =>
{
    return new RegistroService().ListarRegistros(ObterUsuarioId(user)).Select(ParaResposta);
});

registrosGroup.MapGet("/{id}", (int id, ClaimsPrincipal user) =>
{
    var registro = new RegistroService().BuscarPorId(id, ObterUsuarioId(user));
    return registro is null ? Results.NotFound() : Results.Ok(ParaResposta(registro));
});

registrosGroup.MapPost("/", ([FromBody] RegistroDto dto, ClaimsPrincipal user) =>
{
    var registro = new Registro { Titulo = dto.Titulo, Conteudo = dto.Conteudo };
    new RegistroService().AdicionarRegistro(registro, ObterUsuarioId(user));
    return Results.Created($"/registros/{registro.Id}", ParaResposta(registro));
});

registrosGroup.MapPut("/{id}", (int id, [FromBody] RegistroDto dto, ClaimsPrincipal user) =>
{
    var registro = new Registro { Id = id, Titulo = dto.Titulo, Conteudo = dto.Conteudo };
    var atualizado = new RegistroService().AtualizarRegistro(registro, ObterUsuarioId(user));
    return atualizado ? Results.Ok("Registro atualizado com sucesso!") : Results.NotFound();
});

registrosGroup.MapDelete("/{id}", (int id, ClaimsPrincipal user) =>
{
    var registro = new Registro { Id = id };
    var removido = new RegistroService().RemoverRegistro(registro, ObterUsuarioId(user));
    return removido ? Results.Ok("Registro removido com sucesso!") : Results.NotFound();
});

app.Run();
