using Inventory_Management_dotnet.Common;
using Inventory_Management_dotnet.Exceptions;
using Inventory_Management_dotnet.Models.DTOs.Request;
using Inventory_Management_dotnet.Models.DTOs.Response;
using Inventory_Management_dotnet.Models.Entities;
using Inventory_Management_dotnet.Repositories.Interfaces;
using Inventory_Management_dotnet.Services.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Inventory_Management_dotnet.Services;

public class UserService : IUserService
{
    private readonly UserManager<AppUser> _userManager;
    private readonly ILogger<IUserService> _logger;

    private readonly IUserRepository _userRepository;

    public UserService(UserManager<AppUser> userManager, ILogger<IUserService> logger, IUserRepository userRepository)
    {
        _userManager = userManager;
        _logger = logger;
        _userRepository = userRepository;
    }

    public async Task<PageResult<UserResponseDto>> GetAllUsers(UserQueryRequest userQueryRequest)
    {
        _logger.LogInformation($"Getting Users");
        if(userQueryRequest.Page < 1)
        {
            _logger.LogError($"Invalid Page Number");
            throw new BadRequestException("Page cannot be negative");
        }

        if(userQueryRequest.PageSize < 1 || userQueryRequest.PageSize > 100)
        {
            _logger.LogError($"Invalid Page size");
            throw new BadRequestException("Page must be between 1 and 100");
        }

        // Skip((Page - 1) * PageSize) is int math in the repository, a huge Page overflows into a negative OFFSET
        if((long)(userQueryRequest.Page - 1) * userQueryRequest.PageSize > int.MaxValue)
        {
            _logger.LogWarning("Page {page} is too large for page size {pageSize}", userQueryRequest.Page, userQueryRequest.PageSize);
            throw new BadRequestException("Page is too large");
        }

        PageResult<AppUser> users  =await _userRepository.GetAllUsers(userQueryRequest);
        return new PageResult<UserResponseDto>
        {
            Items = users.Items.Select(MapUser),
            Page = users.Page,
            PageSize = users.PageSize,
            TotalCount = users.TotalCount
        };

    }

    public async Task<UserResponseDto> GetUserById(Guid id)
    {
        _logger.LogInformation("Getting User with ID: {id}", id);

        AppUser? user = await _userRepository.GetUserById(id);
        
        if(user is null)
        {
            _logger.LogWarning("User with {id} was not found", id);
           throw new NotFoundException("User", id);
        }

        return MapUser(user);
    }

    public async Task<UpdateUserResponseDto> UpdateUser(UpdateUserRequestDto updateUserResponseDto, Guid id, string? callerId, bool callerIsAdmin)
    {
        _logger.LogInformation("Updating User with ID: {id}", id);

        // the caller id comes from the token's sub claim, a missing or malformed one means the token is unusable
        if(!Guid.TryParse(callerId, out Guid callerGuid))
        {
            _logger.LogWarning("Update of User {id} rejected: caller has no valid sub claim", id);
            throw new UnauthorizedException("Invalid user, please log in again");
        }

        // checked before loading the user so Staff cannot probe which ids exist (403, not 404)
        if(!callerIsAdmin && callerGuid != id)
        {
            _logger.LogWarning("User {callerId} is not allowed to update User {id}", callerGuid, id);
            throw new ForbiddenException("You can only update your own account");
        }

        AppUser? user = await _userManager.FindByIdAsync(id.ToString());
        if(user is null)
        {
            _logger.LogWarning("User with {id} not found", id);
            throw new NotFoundException("User", id);
        }

        if(updateUserResponseDto.Age.HasValue)
        {
            _logger.LogInformation("Update user Age");
            user.Age = updateUserResponseDto.Age.Value;
        }

        if(updateUserResponseDto.Name != null)
        {
            _logger.LogInformation("Update user Name");
            user.Name = updateUserResponseDto.Name;
        }

        if(updateUserResponseDto.Email != null)
        {
            _logger.LogInformation("Update user Email");
            await _userManager.SetEmailAsync(user, updateUserResponseDto.Email);
        }

        if(updateUserResponseDto.Gender.HasValue)
        {
            _logger.LogInformation("Update user Gender");
            user.Gender = updateUserResponseDto.Gender.Value;
        }

        var result = await _userManager.UpdateAsync(user);

        // Fail hard with errors
        if(result.Errors != null)
        {
            foreach(var error in result.Errors)
            {
                throw new ValidationException(error.Code, error.Description);
            }
        }

        // map to DTO
        UpdateUserResponseDto dto = new UpdateUserResponseDto
        {
            Name = user.Name,
            Age = user.Age,
            Email = user.Email!
        };

        return dto;

    }

    /*
        Single AppUser -> DTO mapping for all methods.
        Orders are only filled when the repository includes them (GetAllUsers does, GetUserById does not).
    */
    private static UserResponseDto MapUser(AppUser user)
    {
        return new UserResponseDto
        {
            Id = user.Id,
            Name = user.Name,
            Email = user.Email!,
            Gender = user.Gender,
            CreatedAt = user.CreatedAt,
            Orders = user.Orders.Select(MapOrder).ToList()
        };
    }

    /*
        Order mapping for the user listing. GetAllUsers includes Orders.Items.Product, so line items
        are filled there. GetUserById doesn't load orders at all, so its Orders stay [].
    */
    private static OrderResponseDto MapOrder(Order order)
    {
        return new OrderResponseDto
        {
            Id = order.Id,
            Total_items = order.Total_items,
            Total_price = order.Total_price,
            Delivery_address = order.Delivery_address,
            CreatedAt = order.CreatedAt,
            Delivery_date = order.Delivery_date,
            Order_status = order.Order_status,
            Items = order.Items.Select(i => new OrderItemResponseDto
            {
                ProductId = i.ProductId,
                ProductName = i.Product.Name,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                LineTotal = i.Quantity * i.UnitPrice
            }).ToList()
        };
    }
}
