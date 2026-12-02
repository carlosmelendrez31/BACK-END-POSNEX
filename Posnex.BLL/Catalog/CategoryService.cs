using Posnex.Entities;

namespace Posnex.BLL.Catalog;

public sealed class CategoryService(ICategoryRepository repository) : ICategoryService
{
    public async Task<IReadOnlyList<Category>> ListAsync(Guid businessId, Guid userId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        return await repository.ListAsync(businessId, cancellationToken);
    }

    public async Task<Category?> GetAsync(Guid businessId, Guid categoryId, Guid userId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        return await repository.GetAsync(businessId, categoryId, cancellationToken);
    }

    public async Task<Category> CreateAsync(Guid businessId, Guid userId, CategoryCommand command, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        var name = Validate(command);
        if (await repository.NameExistsAsync(businessId, name, null, cancellationToken))
            throw new CatalogValidationException("Ya existe una categoría con ese nombre en este negocio.");

        var now = DateTimeOffset.UtcNow;
        var category = new Category(Guid.NewGuid(), businessId, name, NormalizeDescription(command.Description), now);
        await repository.AddAsync(category, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return category;
    }

    public async Task<Category?> UpdateAsync(Guid businessId, Guid categoryId, Guid userId, CategoryCommand command, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        var category = await repository.GetAsync(businessId, categoryId, cancellationToken);
        if (category is null) return null;
        var name = Validate(command);
        if (await repository.NameExistsAsync(businessId, name, categoryId, cancellationToken))
            throw new CatalogValidationException("Ya existe una categoría con ese nombre en este negocio.");
        category.Update(name, NormalizeDescription(command.Description), DateTimeOffset.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return category;
    }

    public async Task<bool> DeleteAsync(Guid businessId, Guid categoryId, Guid userId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        var category = await repository.GetAsync(businessId, categoryId, cancellationToken);
        if (category is null) return false;
        if (await repository.HasProductsAsync(businessId, categoryId, cancellationToken))
            throw new CatalogValidationException("No puedes eliminar una categoría que todavía tiene productos.");
        category.SoftDelete(DateTimeOffset.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task EnsureOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken)
    {
        if (!await repository.IsBusinessOwnerAsync(businessId, userId, cancellationToken))
            throw new PosnexResourceNotFoundException("No se encontró el negocio.");
    }

    private static string Validate(CategoryCommand command)
    {
        var name = command.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 80)
            throw new CatalogValidationException("El nombre de categoría es obligatorio y admite hasta 80 caracteres.");
        if (command.Description?.Length > 500)
            throw new CatalogValidationException("La descripción admite hasta 500 caracteres.");
        return name;
    }

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
