using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace InfMen.Api.Sesion;

public sealed class SesionOpciones
{
    public const string Seccion = "Sesion";
    public const string Emisor = "infmen";

    [Required(ErrorMessage = "Falta Sesion:Clave. Ver README.md.")]
    [MinLength(32, ErrorMessage = "Sesion:Clave debe tener al menos 32 caracteres.")]
    public string Clave { get; init; } = "";

    [Range(1, 24)]
    public int Horas { get; init; } = 8;

    // Es un método y no una propiedad: la validación lee todas las propiedades, y con la clave vacía esta fallaría antes de avisar.
    public SymmetricSecurityKey CrearClaveDeFirma() => new(Encoding.UTF8.GetBytes(Clave));
}
