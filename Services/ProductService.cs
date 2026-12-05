using Inventory_Management_dotnet.Common;
using Inventory_Management_dotnet.Exceptions;
using Inventory_Management_dotnet.Models.DTOs.Request;
using Inventory_Management_dotnet.Models.DTOs.Response;
using Inventory_Management_dotnet.Models.Entities;
using Inventory_Management_dotnet.Repositories.Interfaces;
using Inventory_Management_dotnet.Services.Interfaces;

namespace Inventory_Management_dotnet.Services;

public class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;
    private readonly ILogger<IProductService> _logger;

    public ProductService(IProductRepository productRepository, ILogger<IProductService> logger)
    {
        _productRepository = productRepository;
        _logger = logger;
    }

    public async Task<ProductResponseDto> CreateProduct(ProductRequestDto productRequestDto)
    {
        Product newProduct = new()
        {
            Name = productRequestDto.Name,
            Description = productRequestDto.Description,
            Category = productRequestDto.Category,
            Quantity = productRequestDto.Quantity,
            Price = productRequestDto.Price
        };

        _logger.LogInformation("Creating product with the Data: {data}", productRequestDto);

        Product response = await _productRepository.CreateProduct(newProduct);

        _logger.LogInformation("Created Product with ID: {id}", response.Id);

        return MapProduct(response);
    }

    public async Task<PageResult<ProductResponseDto>> GetAllProducts (ProductQueryRequest productQueryRequest)
    {
        _logger.LogInformation($"Getting Products");

        if(productQueryRequest.Page < 1)
        {
            _logger.LogError($"Invalid Page Number");
            throw new BadRequestException("Page cannot be negative");
        }

        if(productQueryRequest.PageSize < 1 || productQueryRequest.PageSize > 100)
        {
            _logger.LogError($"Invalid Page size");
            throw new BadRequestException("Page must be between 1 and 100");
        }

        // Skip((Page - 1) * PageSize) is int math in the repository, a huge Page overflows into a negative OFFSET
        if((long)(productQueryRequest.Page - 1) * productQueryRequest.PageSize > int.MaxValue)
        {
            _logger.LogWarning("Page {page} is too large for page size {pageSize}", productQueryRequest.Page, productQueryRequest.PageSize);
            throw new BadRequestException("Page is too large");
        }

        PageResult<Product> products = await _productRepository.GetAllProducts(productQueryRequest);

        return new PageResult<ProductResponseDto>
        {
            Items = products.Items.Select(MapProduct),
            Page = products.Page,
            PageSize = products.PageSize,
            TotalCount = products.TotalCount
        };
    }

    public async Task<ProductResponseDto> GetProductById (Guid id)
    {
        _logger.LogInformation("Getting Product with ID: {id}", id);

        Product? product = await _productRepository.GetProductById(id);

        if(product is null)
        {
            _logger.LogWarning("Product with {id} was not found", id);
           throw new NotFoundException("Product", id);
        }

        return MapProduct(product);
    }

    // Single Product -> DTO mapping for all methods
    private static ProductResponseDto MapProduct(Product product)
    {
        return new ProductResponseDto
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Category = product.Category,
            Quantity = product.Quantity,
            Price = product.Price,
            ProductImages = product.Images.Select(MapProductImage).ToList()
        };
    }

    private static ProductImageResponseDto MapProductImage(ProductImage image)
    {
        return new ProductImageResponseDto
        {
            Id = image.Id,
            ImageUrl = image.ImageUrl
        };
    }
}