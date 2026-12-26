using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Repositories;

public sealed class MenuRepository : IMenuRepository
{
    private readonly ApplicationDbContext _dbContext;

    public MenuRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<MenuCategory>> ListCategoriesAsync(CancellationToken cancellationToken = default) =>
        await _dbContext.MenuCategories
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

    public Task<MenuCategory?> GetCategoryByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.MenuCategories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task AddCategoryAsync(MenuCategory category, CancellationToken cancellationToken = default) =>
        await _dbContext.MenuCategories.AddAsync(category, cancellationToken);

    public void RemoveCategory(MenuCategory category) =>
        _dbContext.MenuCategories.Remove(category);

    public async Task<IReadOnlyList<MenuItem>> ListItemsAsync(Guid? categoryId = null, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.MenuItems
            .Include(i => i.Category)
            .Include(i => i.Ingredients)
            .Include(i => i.Allergens)
            .Include(i => i.Availabilities)
            .AsQueryable();

        if (categoryId.HasValue)
        {
            query = query.Where(i => i.MenuCategoryId == categoryId.Value);
        }

        return await query
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MenuCategory>> GetPublicCategoriesWithItemsAsync(Guid restaurantId, CancellationToken cancellationToken = default) =>
        await _dbContext.MenuCategories
            .AsNoTracking()
            .Where(c => c.RestaurantId == restaurantId && c.IsActive)
            .Include(c => c.Items)
                .ThenInclude(i => i.Ingredients)
            .Include(c => c.Items)
                .ThenInclude(i => i.Allergens)
            .Include(c => c.Items)
                .ThenInclude(i => i.Availabilities)
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

    public Task<MenuItem?> GetItemByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.MenuItems
            .Include(i => i.Category)
            .Include(i => i.Ingredients)
            .Include(i => i.Allergens)
            .Include(i => i.Availabilities)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public async Task AddItemAsync(MenuItem item, CancellationToken cancellationToken = default) =>
        await _dbContext.MenuItems.AddAsync(item, cancellationToken);

    public void RemoveItem(MenuItem item) =>
        _dbContext.MenuItems.Remove(item);

    public Task<MenuIngredient?> GetIngredientByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.MenuIngredients.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public async Task AddIngredientAsync(MenuIngredient ingredient, CancellationToken cancellationToken = default) =>
        await _dbContext.MenuIngredients.AddAsync(ingredient, cancellationToken);

    public void RemoveIngredient(MenuIngredient ingredient) =>
        _dbContext.MenuIngredients.Remove(ingredient);

    public Task<MenuAllergen?> GetAllergenByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.MenuAllergens.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task AddAllergenAsync(MenuAllergen allergen, CancellationToken cancellationToken = default) =>
        await _dbContext.MenuAllergens.AddAsync(allergen, cancellationToken);

    public void RemoveAllergen(MenuAllergen allergen) =>
        _dbContext.MenuAllergens.Remove(allergen);

    public Task<MenuAvailability?> GetAvailabilityByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.MenuAvailabilities.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task AddAvailabilityAsync(MenuAvailability availability, CancellationToken cancellationToken = default) =>
        await _dbContext.MenuAvailabilities.AddAsync(availability, cancellationToken);

    public void RemoveAvailability(MenuAvailability availability) =>
        _dbContext.MenuAvailabilities.Remove(availability);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
