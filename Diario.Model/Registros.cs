using System.Text.Json.Serialization;

public class Registro
{
    public int Id {get; set; }
    public string Titulo {get; set;}
    public DateTime Data {get; set;}
    public string Conteudo {get; set;}
    [JsonIgnore]
    public Usuario Usuario {get; set;}
    public int UsuarioId {get; set;}
}