using ProductApi.Models;

namespace ProductApi.Services;

public interface IAuthService
{
    Task<User?> RegisterAsync(string email, string password, string role = "User");
    Task<string?> LoginAsync(string email, string password);
}
