using System.Security.Claims;
using System.Text.Json;
using HRManagement.API.DTOs;

namespace HRManagement.API.Services.AI;

public interface IAIToolRegistry
{
    Task<AIToolResult> ExecuteAsync(string toolName, JsonElement arguments, ClaimsPrincipal user, CancellationToken ct);
}
