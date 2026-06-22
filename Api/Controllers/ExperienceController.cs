using Api.Services;
using Microsoft.AspNetCore.Mvc;
using Shared.DTOs;

namespace Api.Controllers;

[ApiController]
[Route("api/skills")]
public class ExperienceController : ControllerBase
{
    private readonly ExperienceService _xpService;
    
    public ExperienceController(ExperienceService xpService) 
    {
        _xpService = xpService;
    }

    [HttpPost("gain-xp")]
    public ActionResult<AddExperienceResponse> GainExperience([FromBody] AddExperienceRequest req)
    {
        Console.WriteLine("API: Experience gain request!");
        if (req == null || req.Amount <= 0)
            return BadRequest("Invalid experience amount requested.");

        var res = _xpService.AddExperience(req);
        Console.WriteLine("API: Experience gain response! 200 OK");
        return Ok(res);
    }
}