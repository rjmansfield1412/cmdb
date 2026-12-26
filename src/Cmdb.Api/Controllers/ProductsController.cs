using Cmdb.Api.Identity;
using Cmdb.Application.Catalog;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Controllers;

[ApiController]
[Route("api/catalog/products")]
public sealed class ProductsController(ProductCatalogService products) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ProductDto>> List([FromQuery] ProductType? type, CancellationToken cancellationToken) =>
        products.ListAsync(type, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<ProductDto> Get(Guid id, CancellationToken cancellationToken) => products.GetAsync(id, cancellationToken);

    /// <summary>How many VMs and applications use the product. Read it before an edit, to warn people.</summary>
    [HttpGet("{id:guid}/usage")]
    public Task<CatalogUsageDto> Usage(Guid id, CancellationToken cancellationToken) => products.GetUsageAsync(id, cancellationToken);

    [HttpPost]
    [RequireRole(Role.Editor)]
    public async Task<ActionResult<ProductDto>> Create(ProductInput input, CancellationToken cancellationToken)
    {
        var product = await products.CreateAsync(input, cancellationToken).ConfigureAwait(false);
        return CreatedAtAction(nameof(Get), new { id = product.Id }, product);
    }

    [HttpPut("{id:guid}")]
    [RequireRole(Role.Administrator)]
    public Task<ProductDto> Update(Guid id, ProductInput input, CancellationToken cancellationToken) => products.UpdateAsync(id, input, cancellationToken);

    [HttpDelete("{id:guid}")]
    [RequireRole(Role.Administrator)]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await products.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        return NoContent();
    }
}
