using System.Net;

namespace Inventory_Management_dotnet.Exceptions;

public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message) : base(message, HttpStatusCode.Forbidden) {}
}
