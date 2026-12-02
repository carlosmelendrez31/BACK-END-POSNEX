using Posnex.Entities;

namespace Posnex.BLL.Catalog;

public sealed class StockMovementService(
    IStockMovementRepository movementRepository,
    IProductRepository productRepository) : IStockMovementService
{
    public async Task<IReadOnlyList<StockMovement>> ListAsync(
        Guid businessId, Guid productId, Guid userId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        if (await productRepository.GetAsync(businessId, productId, cancellationToken) is null)
            throw new PosnexResourceNotFoundException("No se encontró el producto.");
        return await movementRepository.ListAsync(businessId, productId, cancellationToken);
    }

    public async Task<StockMovement> CreateAsync(
        Guid businessId, Guid productId, Guid userId, StockMovementCommand command, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        if (command.ClientRequestId is Guid clientRequestId)
        {
            var existing = await movementRepository.GetByClientRequestIdAsync(
                businessId, clientRequestId, cancellationToken);
            if (existing is not null)
            {
                if (existing.ProductId != productId)
                    throw new CatalogValidationException("El identificador del movimiento ya se utilizó.");
                var existingQuantity = Math.Abs(existing.QuantityDelta);
                var note = string.IsNullOrWhiteSpace(command.Note) ? null : command.Note.Trim();
                if (existing.Type != command.Type || existingQuantity != command.Quantity || existing.Note != note)
                    throw new CatalogValidationException("El identificador del movimiento ya se utilizó con otros datos.");
                return existing;
            }
        }
        var product = await productRepository.GetAsync(businessId, productId, cancellationToken)
            ?? throw new PosnexResourceNotFoundException("No se encontró el producto.");
        if (command.Type is not (StockMovementType.Entry or StockMovementType.Exit))
            throw new CatalogValidationException("El tipo debe ser Entry o Exit.");
        if (command.Quantity <= 0)
            throw new CatalogValidationException("La cantidad debe ser mayor que cero.");
        if (command.Note?.Length > 250)
            throw new CatalogValidationException("La nota admite hasta 250 caracteres.");

        var now = DateTimeOffset.UtcNow;
        var delta = command.Type == StockMovementType.Entry ? command.Quantity : -command.Quantity;
        int before;
        try
        {
            before = product.ApplyStockDelta(delta, now);
        }
        catch (InvalidOperationException exception)
        {
            throw new CatalogValidationException(exception.Message);
        }

        var movement = new StockMovement(Guid.NewGuid(), businessId, productId, userId,
            command.Type, delta, before, product.Stock,
            string.IsNullOrWhiteSpace(command.Note) ? null : command.Note.Trim(), now,
            command.ClientRequestId);
        await movementRepository.AddAsync(movement, cancellationToken);
        await movementRepository.SaveChangesAsync(cancellationToken);
        return movement;
    }

    private async Task EnsureOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken)
    {
        if (!await movementRepository.IsBusinessOwnerAsync(businessId, userId, cancellationToken))
            throw new PosnexResourceNotFoundException("No se encontró el negocio.");
    }
}
