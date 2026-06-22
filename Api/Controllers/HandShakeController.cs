using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("handshake")]
public class HandshakeController : ControllerBase
{
    [HttpGet("get")]
    public ActionResult GetHandShake()
    {
        return Ok("Handshake successful!"); 
    }
}