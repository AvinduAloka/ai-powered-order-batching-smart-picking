using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xtrena.Api.Domain;
using Xtrena.Api.Domain.Constants;
using Xtrena.Api.Persistence;
using Xtrena.Api.SharedKernel.Errors;
using Xtrena.Api.SharedKernel.Identity;
using Xtrena.Api.SharedKernel.Persistence;

namespace Xtrena.Api.Features.MasterData.Common;

public static class MasterDataValidation
{
    //Normalisation
    public static string NormaliseCode(string? value) =>
        (value ?? string.Empty).Trim().ToUpperInvariant();

    public static string? NormaliseText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // FR-003 / FR-004 validation
    public static IReadOnlyList<string> ValidateProduct(ProductWriteRequest request)
    {
        var errors = new List<string>();

        RequireCode(request.Sku, "SKU", 64, errors);
        RequireText(request.Name, "Name", 200, errors);

        if (request.Description is { Length: > 1000 })
            errors.Add("Description must be 1000 characters or fewer.");

        if (request.CategoryId <= 0)
            errors.Add("CategoryId is required.");

        if (request.SupplierId is <= 0)
            errors.Add("SupplierId must be a positive id when supplied.");

        // FR-003: weight and volume must be greater than zero -> 422.
        if (request.WeightKg <= 0m)
            errors.Add("WeightKg must be greater than zero.");

        if (request.VolumeM3 <= 0m)
            errors.Add("VolumeM3 must be greater than zero.");

        if (request.ReorderPoint is < 0m)
            errors.Add("ReorderPoint must be zero or greater.");

        if (request.ReorderQty is < 0m)
            errors.Add("ReorderQty must be zero or greater.");

        return errors;
    }

    public static IReadOnlyList<string> ValidateCategory(CategoryWriteRequest request)
    {
        var errors = new List<string>();
        RequireCode(request.Code, "Code", 32, errors);
        RequireText(request.Name, "Name", 200, errors);

        if (request.ParentId is <= 0)
            errors.Add("ParentId must be a positive id when supplied.");

        return errors;
    }

    public static IReadOnlyList<string> ValidateSupplier(SupplierWriteRequest request)
    {
        var errors = new List<string>();
        RequireCode(request.Code, "Code", 32, errors);
        RequireText(request.Name, "Name", 200, errors);

        if (request.ContactEmail is { Length: > 256 })
            errors.Add("ContactEmail must be 256 characters or fewer.");

        return errors;
    }

    public static IReadOnlyList<string> ValidateZone(ZoneWriteRequest request)
    {
        var errors = new List<string>();
        RequireCode(request.Code, "Code", 32, errors);
        RequireText(request.Name, "Name", 200, errors);

        if (request.Description is { Length: > 500 })
            errors.Add("Description must be 500 characters or fewer.");

        return errors;
    }

    public static IReadOnlyList<string> ValidateLocation(LocationWriteRequest request)
    {
        var errors = new List<string>();
        var kind = NormaliseCode(request.Kind);

        RequireCode(request.Code, "Code", 64, errors);
        RequireText(request.Name, "Name", 200, errors);

        if (!LocationKinds.All.Contains(kind))
            errors.Add($"Kind must be one of: {string.Join(", ", LocationKinds.All)}.");

        if (request.ZoneId <= 0)
            errors.Add("ZoneId is required.");

        // FR-004: capacity must be greater than zero -> 422.
        if (request.MaxWeightKg <= 0m)
            errors.Add("MaxWeightKg must be greater than zero.");

        if (request.MaxVolumeM3 <= 0m)
            errors.Add("MaxVolumeM3 must be greater than zero.");

        if (request.MaxUnits <= 0)
            errors.Add("MaxUnits must be greater than zero.");

        if (request.X < 0m || request.Y < 0m)
            errors.Add("X and Y must be zero or greater.");

        if (kind == LocationKinds.Aisle)
        {
            if (request.ParentId is not null)
                errors.Add("An AISLE must not have a parent location; its parent is the zone.");
        }
        else if (LocationKinds.LevelOf(kind) > 2 && request.ParentId is null or <= 0)
        {
            errors.Add("ParentId is required for RACK, SHELF and BIN.");
        }

        return errors;
    }

    public static IReadOnlyList<string> ValidateCart(CartWriteRequest request)
    {
        var errors = new List<string>();
        var kind = NormaliseCode(request.Kind);
        var status = NormaliseCode(request.Status);

        RequireCode(request.Code, "Code", 32, errors);

        if (!CartKinds.All.Contains(kind))
            errors.Add($"Kind must be one of: {string.Join(", ", CartKinds.All)}.");

        if (!CartStatuses.All.Contains(status))
            errors.Add($"Status must be one of: {string.Join(", ", CartStatuses.All)}.");

        // FR-015: every cart limit must be positive.
        if (request.MaxWeightKg <= 0m)
            errors.Add("MaxWeightKg must be greater than zero.");

        if (request.MaxVolumeM3 <= 0m)
            errors.Add("MaxVolumeM3 must be greater than zero.");

        if (request.MaxLineItems <= 0)
            errors.Add("MaxLineItems must be greater than zero.");

        if (request.MaxUnits <= 0)
            errors.Add("MaxUnits must be greater than zero.");

        return errors;
    }

    // --------------------------------------------------------------
    // Shared endpoint helpers
    // --------------------------------------------------------------

    public static void ThrowIfInvalid(string message, IReadOnlyList<string> errors)
    {
        if (errors.Count > 0)
            throw new UnprocessableException(message, errors);
    }

    public static void StampCreated<T>(T entity, ICurrentUser caller)
        where T : AuditableIntEntity
    {
        entity.CreatedAtUtc = DateTime.UtcNow;
        entity.CreatedBy = caller.Username ?? "system";
    }

    public static void StampUpdated<T>(T entity, ICurrentUser caller)
        where T : AuditableIntEntity
    {
        entity.UpdatedAtUtc = DateTime.UtcNow;
        entity.UpdatedBy = caller.Username ?? "system";
    }

    public static string? ToRowVersion(byte[]? rowVersion) =>
        rowVersion is null || rowVersion.Length == 0
            ? null
            : Convert.ToBase64String(rowVersion);

    /// <summary>
    /// Optional optimistic concurrency: when If-Match is present, tell EF to
    /// use that base64 rowversion as the original value for the UPDATE.
    /// </summary>
    public static void ApplyIfMatch<T>(XtrenaDbContext db, T entity, string? ifMatch)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
            return;

        byte[] original;
        try
        {
            original = Convert.FromBase64String(ifMatch.Trim().Trim('"'));
        }
        catch (FormatException)
        {
            throw new BadRequestException("If-Match must be a base64 encoded row version.");
        }

        db.Entry(entity).Property("RowVersion").OriginalValue = original;
    }

    public static async Task SaveAsync(
        XtrenaDbContext db, string entityName, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException(entityName);
        }
    }

    // --------------------------------------------------------------
    // Private primitives
    // --------------------------------------------------------------

    private static void RequireCode(
        string? value, string field, int maxLength, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add($"{field} is required.");
            return;
        }

        if (value.Trim().Length > maxLength)
            errors.Add($"{field} must be {maxLength} characters or fewer.");
    }

    private static void RequireText(
        string? value, string field, int maxLength, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add($"{field} is required.");
            return;
        }

        if (value.Trim().Length > maxLength)
            errors.Add($"{field} must be {maxLength} characters or fewer.");
    }
}
