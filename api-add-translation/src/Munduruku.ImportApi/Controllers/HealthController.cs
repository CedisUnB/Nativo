using Microsoft.AspNetCore.Mvc;
using Munduruku.ImportApi.Infrastructure;

namespace Munduruku.ImportApi.Controllers;

[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    private readonly IFirestoreConnectionProvider _firestoreProvider;

    public HealthController(IFirestoreConnectionProvider firestoreProvider)
    {
        _firestoreProvider = firestoreProvider;
    }

    /// <summary>
    /// Verifica a disponibilidade da API e o ambiente Firebase configurado.
    /// </summary>
    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new
        {
            status = "ok",
            servico = "Munduruku.ImportApi",
            ambienteFirebase = _firestoreProvider.Ambiente,
            timestampUtc = DateTimeOffset.UtcNow
        });
    }
}
