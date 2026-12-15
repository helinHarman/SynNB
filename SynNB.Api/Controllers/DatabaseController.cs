
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[ApiController]
[Route("api/database")]
public class DatabaseController : ControllerBase
{
    private readonly SynNBDbContext _db;

    public DatabaseController(SynNBDbContext db)
    {
        _db = db;
    }

    [HttpGet("test")]
    public async Task<IActionResult> TestConnection()
    {
        try
        {
            bool connected = await _db.Database.CanConnectAsync();

            if (connected)
            {
                return Ok(new
                {
                    success = true,
                    message = "Supabase veritabanı bağlantısı başarılı."
                });
            }

            return StatusCode(503, new
            {
                success = false,
                message = "Veritabanına bağlanılamadı."
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                success = false,
                message = "Veritabanı bağlantısı sırasında hata oluştu.",
                detail = ex.Message
            });
        }
    }
}
