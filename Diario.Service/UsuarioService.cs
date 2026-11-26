using Microsoft.AspNetCore.Identity;

public class UsuarioService
{
    private readonly UsuarioBusiness usuarioBusiness = new UsuarioBusiness();
    private readonly UsuarioDAO usuarioDAO = new UsuarioDAO();
    private readonly PasswordHasher<Usuario> passwordHasher = new PasswordHasher<Usuario>();

    public void RegistrarUsuario(string nome, string senha)
    {
        usuarioBusiness.NomeInformado(nome);
        usuarioBusiness.NomeMax(nome);
        usuarioBusiness.SenhaMin(senha);

        if (usuarioDAO.BuscarPorNome(nome) != null)
        {
            throw new ArgumentException("Já existe um usuário com esse nome.");
        }

        var usuario = new Usuario
        {
            Nome = nome
        };
        usuario.Senha = passwordHasher.HashPassword(usuario, senha);

        usuarioDAO.Inserir(usuario);
    }

    public Usuario AutenticarUsuario(string nome, string senha)
    {
        var usuario = usuarioDAO.BuscarPorNome(nome);
        if (usuario == null || passwordHasher.VerifyHashedPassword(usuario, usuario.Senha, senha) == PasswordVerificationResult.Failed)
        {
            throw new ArgumentException("Usuário ou senha inválidos.");
        }

        return usuario;
    }
}