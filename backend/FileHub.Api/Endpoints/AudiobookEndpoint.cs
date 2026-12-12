using System.Security.Claims;
using FileHub.BusinessLogic.Services.Audiobooks;
using FileHub.Downloads;
using FileHub.Extensions;
using Shared;

namespace FileHub.Endpoints;

/// <summary>
/// The player, signed in: a book, its cover, and one track streamed. The folder or file travels as
/// <c>path</c> in the query string, relative to the base path, like the info button's.
/// </summary>
public static class AudiobookEndpoint
{
    public static void MapAudiobookEndpoint(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapGroup("api/audiobooks").RequireAuthorization();

        group.MapGet("{basePathId:guid}", GetAsync);
        group.MapGet("{basePathId:guid}/cover", GetCoverAsync);
        group.MapGet("{basePathId:guid}/stream", StreamAsync);
    }

    private static async Task<IResult> GetAsync(
        Guid basePathId, string? path, ClaimsPrincipal user, IAudiobookService service)
    {
        var result = await service.GetAsync(user.GetUserId(), user.IsInRole(Roles.Admin), basePathId, path ?? string.Empty);
        return result.ToHttpResult();
    }

    private static async Task<IResult> GetCoverAsync(
        Guid basePathId, string? path, ClaimsPrincipal user, IAudiobookService service, HttpContext context)
    {
        var result = await service.GetCoverAsync(user.GetUserId(), user.IsInRole(Roles.Admin), basePathId, path ?? string.Empty);
        if (result.HasError)
        {
            return result.ToHttpResult();
        }

        // Private: answered on the base path's access rules, so no shared cache may keep it.
        context.Response.Headers.CacheControl = "private, max-age=86400";
        return Results.File(result.Value.Data, result.Value.MimeType);
    }

    private static async Task<IResult> StreamAsync(
        Guid basePathId, string? path, ClaimsPrincipal user, IAudiobookService service, HttpContext context)
    {
        var result = await service.ResolveTrackAsync(user.GetUserId(), user.IsInRole(Roles.Admin), basePathId, path ?? string.Empty);
        if (result.HasError)
        {
            return result.ToHttpResult();
        }

        return FileDownload.Play(context, result.Value.FullPath, result.Value.MimeType);
    }
}
