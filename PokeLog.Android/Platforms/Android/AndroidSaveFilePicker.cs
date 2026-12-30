using Android.App;
using Android.Content;
using Android.Provider;
using PokeLog.Services;
using AndroidUri = Android.Net.Uri;

namespace PokeLog.Android.Services;

/// <summary>
/// Android Storage Access Framework (SAF) implementation of <see cref="ISaveFilePicker"/>.
/// Launches ACTION_OPEN_DOCUMENT, resolves OpenableColumns.DisplayName so paired-version
/// filename hints continue working, and reads the content:// stream into a byte[].
/// </summary>
public sealed class AndroidSaveFilePicker : ISaveFilePicker
{
    private static TaskCompletionSource<PickedSaveFile?>? _pendingPick;

    public static void CancelPendingPick()
    {
        var tcs = Interlocked.Exchange(ref _pendingPick, null);
        tcs?.TrySetResult(null);
    }

    public Task<PickedSaveFile?> PickSaveFileAsync(string title = "Open Pokémon Save File (Gen I–IX)")
    {
        var activity = Platform.CurrentActivity;
        if (activity is null)
            return Task.FromResult<PickedSaveFile?>(null);

        var tcs = new TaskCompletionSource<PickedSaveFile?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var existing = Interlocked.CompareExchange(ref _pendingPick, tcs, null);
        if (existing is not null)
            return existing.Task;

        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantPersistableUriPermission);
        intent.SetType("*/*");
        intent.PutExtra(Intent.ExtraTitle, title);

        try
        {
            activity.StartActivityForResult(intent, MainActivity.PickSaveRequestCode);
        }
        catch (Exception ex)
        {
            Interlocked.CompareExchange(ref _pendingPick, null, tcs);
            return Task.FromException<PickedSaveFile?>(
                new InvalidOperationException("No document picker is available on this Android device.", ex));
        }

        return tcs.Task;
    }

    public bool CanReadSourcePath(string? sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
            return false;

        if (!sourcePath.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            return File.Exists(sourcePath);

        var context = global::Android.App.Application.Context;
        var resolver = context?.ContentResolver;
        var uri = AndroidUri.Parse(sourcePath);
        if (resolver is null || uri is null)
            return false;

        try
        {
            bool hasGrant = resolver.PersistedUriPermissions?.Any(p =>
                p.IsReadPermission && string.Equals(p.Uri?.ToString(), sourcePath, StringComparison.Ordinal)) == true;
            if (!hasGrant)
                return false;

            using var cursor = resolver.Query(uri, [IOpenableColumns.DisplayName], null, null, null);
            return cursor is not null && cursor.MoveToFirst();
        }
        catch
        {
            return false;
        }
    }

    public PickedSaveFile? TryReadSourcePath(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
            return null;

        if (!sourcePath.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                if (!File.Exists(sourcePath))
                    return null;

                return new PickedSaveFile(
                    Path.GetFileName(sourcePath),
                    PokemonSaveService.ReadAllBytesShared(sourcePath),
                    sourcePath);
            }
            catch
            {
                return null;
            }
        }

        var context = global::Android.App.Application.Context;
        var resolver = context?.ContentResolver;
        var uri = AndroidUri.Parse(sourcePath);
        if (context is null || resolver is null || uri is null)
            return null;

        try
        {
            string displayName = QueryDisplayName(context, uri) ?? "save.sav";
            using var stream = resolver.OpenInputStream(uri);
            if (stream is null)
                return null;

            byte[] bytes = PokemonSaveService.ReadBoundedBytes(stream, PokemonSaveService.MaxSaveFileBytes, "save file");
            return new PickedSaveFile(displayName, bytes, sourcePath);
        }
        catch
        {
            return null;
        }
    }

    internal static void HandleActivityResult(Activity activity, Result resultCode, Intent? data)
    {
        var tcs = Interlocked.Exchange(ref _pendingPick, null);
        if (tcs is null)
            return;

        if (resultCode != Result.Ok || data?.Data is not AndroidUri uri)
        {
            tcs.TrySetResult(null);
            return;
        }

        string? persistedUri = null;
        try
        {
            activity.ContentResolver?.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission);
            persistedUri = uri.ToString();
        }
        catch
        {
            // Some document providers don't support persistable URI grants; fall back to one-time import.
        }

        var appContext = activity.ApplicationContext ?? activity;
        _ = Task.Run(() =>
        {
            try
            {
                string displayName = QueryDisplayName(appContext, uri) ?? "save.sav";
                using var stream = appContext.ContentResolver?.OpenInputStream(uri);
                if (stream is null)
                {
                    tcs.TrySetException(new IOException("Could not open the selected save file stream."));
                    return;
                }

                byte[] bytes = PokemonSaveService.ReadBoundedBytes(stream, PokemonSaveService.MaxSaveFileBytes, "save file");
                tcs.TrySetResult(new PickedSaveFile(displayName, bytes, persistedUri));
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });
    }

    private static string? QueryDisplayName(Context context, AndroidUri uri)
    {
        try
        {
            using var cursor = context.ContentResolver?.Query(
                uri,
                [IOpenableColumns.DisplayName],
                null,
                null,
                null);

            if (cursor is not null && cursor.MoveToFirst())
            {
                int idx = cursor.GetColumnIndex(IOpenableColumns.DisplayName);
                if (idx >= 0)
                    return cursor.GetString(idx);
            }
        }
        catch
        {
            // Some providers throw on DisplayName queries; fall back to LastPathSegment.
        }

        return uri.LastPathSegment;
    }
}
