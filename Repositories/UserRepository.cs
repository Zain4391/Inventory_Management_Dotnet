using Inventory_Management_dotnet.Common;
using Inventory_Management_dotnet.Data;
using Inventory_Management_dotnet.Models.Entities;
using Inventory_Management_dotnet.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_dotnet.Repositories;

public class UserRepository : IUserRepository
{
    private readonly AppDbContext _userContext;

    public UserRepository(AppDbContext userContext)
    {
        _userContext = userContext;
    }

    public async Task<PageResult<AppUser>> GetAllUsers(UserQueryRequest userQueryRequest)
    {
        // split query: users -> orders -> items -> product in one JOIN would repeat each user's columns per item row
        IQueryable<AppUser> query = _userContext.Users.AsNoTracking()
            .Include(u => u.Orders)
                .ThenInclude(o => o.Items)
                    .ThenInclude(i => i.Product)
            .AsSplitQuery();

        if(!string.IsNullOrEmpty(userQueryRequest.Name))
        {
            query = query.Where(p => p.Name == userQueryRequest.Name);
        }

        if(userQueryRequest.Gender.HasValue)
        {
            query = query.Where(p => p.Gender == userQueryRequest.Gender.Value);
        }

        if(userQueryRequest.MinAge.HasValue)
        {
            query = query.Where(p => p.Age >= userQueryRequest.MinAge);
        }

        if(userQueryRequest.MaxAge.HasValue)
        {
            query = query.Where(p => p.Age <= userQueryRequest.MaxAge);
        }

        // Id tie-breaker keeps paging deterministic, split queries need a stable order across their round trips
        query = userQueryRequest.SortBy?.ToLower() switch
        {
            "createdat" => userQueryRequest.SortDescending
                ? query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id)
                : query.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id),

            "name" => userQueryRequest.SortDescending
                ? query.OrderByDescending(p => p.Name).ThenBy(p => p.Id)
                : query.OrderBy(p => p.Name).ThenBy(p => p.Id),

            _ => query.OrderBy(p => p.Name).ThenBy(p => p.Id)
        };

        var totalCount = await query.CountAsync();
        var appUsers = await query.Skip((userQueryRequest.Page - 1) * userQueryRequest.PageSize)
        .Take(userQueryRequest.PageSize)
        .ToListAsync();

        PageResult<AppUser> dto = new PageResult<AppUser>
        {
            Items = appUsers,
            Page = userQueryRequest.Page,
            PageSize = userQueryRequest.PageSize,
            TotalCount = totalCount
        };

        return dto;
    }

    public async Task<AppUser?> GetUserById(Guid id)
    {
        AppUser? user = await _userContext.Users.FirstOrDefaultAsync(u => u.Id == id);
        return user;
    }
}