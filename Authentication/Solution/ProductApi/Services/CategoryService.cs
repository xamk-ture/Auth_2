using ProductApi.Common;
using ProductApi.Mappings;
using ProductApi.Models;
using ProductApi.Models.Dtos;
using ProductApi.Repositories;

namespace ProductApi.Services;

public class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _repository;
    private readonly ILogger<CategoryService> _logger;

    public CategoryService(ICategoryRepository repository, ILogger<CategoryService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<Result<List<CategoryResponse>>> GetAllAsync()
    {
        try
        {
            List<Category> categories = await _repository.GetAllAsync();
            List<CategoryResponse> response = categories.Select(c => c.ToResponse()).ToList();
            return Result.Success(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Virhe kategorioiden haussa");
            return Result.Failure<List<CategoryResponse>>("Kategorioiden haku epäonnistui");
        }
    }

    public async Task<Result<PagedResult<CategoryResponse>>> GetAllPagedAsync(int page, int pageSize)
    {
        try
        {
            if (page < 1)
                return Result.Failure<PagedResult<CategoryResponse>>(
                    "Sivunumero ei voi olla pienempi kuin 1");

            if (pageSize < 1 || pageSize > PagedResult<CategoryResponse>.MaxPageSize)
                return Result.Failure<PagedResult<CategoryResponse>>(
                    $"Sivukoon on oltava välillä 1-{PagedResult<CategoryResponse>.MaxPageSize}");

            var (items, totalCount) = await _repository.GetPagedAsync(page, pageSize);

            var pagedResult = new PagedResult<CategoryResponse>
            {
                Items = items.Select(c => c.ToResponse()).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };

            return Result.Success(pagedResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Virhe kategorioiden sivutetussa haussa");
            return Result.Failure<PagedResult<CategoryResponse>>("Kategorioiden haku epäonnistui");
        }
    }

    public async Task<Result<CategoryResponse>> GetByIdAsync(int id)
    {
        try
        {
            Category? category = await _repository.GetByIdAsync(id);

            if (category == null)
                return Result.Failure<CategoryResponse>($"Kategoriaa {id} ei löytynyt");

            return Result.Success(category.ToResponse());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Virhe kategorian haussa: {CategoryId}", id);
            return Result.Failure<CategoryResponse>("Kategorian haku epäonnistui");
        }
    }

    public async Task<Result<CategoryResponse>> CreateAsync(CreateCategoryRequest request)
    {
        try
        {
            Category category = request.ToEntity();
            Category created = await _repository.AddAsync(category);
            return Result.Success(created.ToResponse());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Virhe kategorian luomisessa: {CategoryName}", request.Name);
            return Result.Failure<CategoryResponse>("Kategorian luominen epäonnistui");
        }
    }

    public async Task<Result> DeleteAsync(int id)
    {
        try
        {
            bool deleted = await _repository.DeleteAsync(id);

            if (!deleted)
                return Result.Failure($"Kategoriaa {id} ei löytynyt");

            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Virhe kategorian poistamisessa: {CategoryId}", id);
            return Result.Failure("Kategorian poistaminen epäonnistui");
        }
    }
}
