using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;

namespace BookIt.API.Infrastructure;

public static class CodigoAleatorio
{
    /// <summary>Código de 192 bits apto para un link: quien lo tiene, tiene acceso.</summary>
    public static string Nuevo() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(24));
}
