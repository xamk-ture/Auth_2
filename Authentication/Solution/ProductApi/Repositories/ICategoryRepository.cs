using ProductApi.Models;

namespace ProductApi.Repositories;

public interface ICategoryRepository
{
    Task<List<Category>> GetAllAsync();
    Task<(List<Category> Items, int TotalCount)> GetPagedAsync(int page, int pageSize);
    Task<Category?> GetByIdAsync(int id);
    Task<Category> AddAsync(Category category);
    Task<bool> DeleteAsync(int id);
}
