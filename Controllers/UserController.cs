using Microsoft.AspNetCore.Mvc;
using Sentry;
using userService.Data;
using userService.Models;
using System.Security.Cryptography;
using System.Text;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;

namespace userService.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UserController : ControllerBase
    {
        private readonly AppDbContext _context;

        public UserController(AppDbContext context)
        {
            _context = context;
        }

        // Basis endpoint
        [HttpGet]
        public IActionResult Get()
        {
            SentrySdk.CaptureMessage("Hello Sentry!");
            return Ok(new { message = "Hello from userService" });
        }

        // Maak een nieuwe (dummy) user aan
        [HttpPost]
        public IActionResult CreateRandomUser()
        {
            var user = new User
            {
                Username = $"user{Guid.NewGuid().ToString().Substring(0, 8)}",
                Name = $"Name{Random.Shared.Next(1000, 9999)}",
                Password = HashPassword(Guid.NewGuid().ToString()),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _context.Users.Add(user);
            _context.SaveChanges();

            SentrySdk.CaptureMessage($"Nieuwe user aangemaakt in userservice: {user.Username}");

            return Ok(new { user.Id, user.Username, user.Name, user.CreatedAt });
        }

        [HttpPost("login")]
        public IActionResult Login([FromBody] LoginDto dto)
        {
            var user = _context.Users.FirstOrDefault(u => u.Username == dto.Username);
            if (user == null || !VerifyPassword(dto.Password, user.Password))
            {
                return Unauthorized(new { message = "Ongeldige login" });
            }

            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes("JOUW_SUPER_GEHEIME_KEY_HIER");

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(new[] {
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, "User") // later evt. Admin
        }),
                Expires = DateTime.UtcNow.AddHours(1),
                Issuer = "TheSlapBackend",
                Audience = "TheSlapFrontend",
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
            };

            var token = tokenHandler.CreateToken(tokenDescriptor);
            var jwt = tokenHandler.WriteToken(token);

            return Ok(new { token = jwt });
        }


        // ✅ GDPR - Inzage
        [HttpGet("{id}")]
        public IActionResult GetUser(Guid id)
        {
            var user = _context.Users.Find(id);
            if (user == null)
            {
                return NotFound(new { message = "Gebruiker niet gevonden" });
            }

            return Ok(new
            {
                user.Id,
                user.Username,
                user.Name,
                user.CreatedAt,
                user.UpdatedAt
            });
        }

        // ✅ GDPR - Vergetelheid
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public IActionResult DeleteUser(Guid id)
        {
            var user = _context.Users.Find(id);
            if (user == null)
            {
                return NotFound(new { message = "Gebruiker niet gevonden" });
            }

            _context.Users.Remove(user);
            _context.SaveChanges();

            SentrySdk.CaptureMessage($"Gebruiker verwijderd: {user.Username}");

            return Ok(new { message = "Gebruiker succesvol verwijderd" });
        }

        // ✅ GDPR - Rectificatie
        [Authorize(Roles = "Admin")]
        [HttpPut("{id}")]
        public IActionResult UpdateUser(Guid id, [FromBody] UpdateUserDto dto)
        {
            var user = _context.Users.Find(id);
            if (user == null)
            {
                return NotFound(new { message = "Gebruiker niet gevonden" });
            }

            user.Name = dto.Name ?? user.Name;
            user.UpdatedAt = DateTime.UtcNow;

            _context.SaveChanges();

            SentrySdk.CaptureMessage($"Gebruiker geüpdatet: {user.Username}");

            return Ok(new
            {
                user.Id,
                user.Username,
                user.Name,
                user.CreatedAt,
                user.UpdatedAt
            });
        }

        // Interne helper voor wachtwoord hashing
        private static string HashPassword(string password)
        {
            return BCrypt.Net.BCrypt.HashPassword(password);
        }

        public static bool VerifyPassword(string input, string hashedPassword)
        {
            return BCrypt.Net.BCrypt.Verify(input, hashedPassword);
        }
    }
}
