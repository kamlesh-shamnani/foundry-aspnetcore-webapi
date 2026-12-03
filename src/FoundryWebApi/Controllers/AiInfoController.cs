using FoundryWebApi.AI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace FoundryWebApi.Controllers;

/// <summary>
/// Shows which provider and model are in use. After you switch the config,
/// call this to prove the same API now talks to a different model.
/// </summary>
[ApiController]
[Route("api/ai-info")]
public class AiInfoController(IOptions<AiSettings> options) : ControllerBase
{
    // GET /api/ai-info
    [HttpGet]
    public IActionResult Get()
    {
        var settings = options.Value;
        return Ok(new
        {
            provider = settings.Provider,
            endpoint = settings.Current.Endpoint,
            model = settings.Current.Model
        });
    }
}
