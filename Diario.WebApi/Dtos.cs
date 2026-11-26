public record UsuarioDto(string Nome, string Senha);

public record RegistroDto(string Titulo, string Conteudo);

public record RegistroResponseDto(int Id, string Titulo, DateTime Data, string Conteudo);
