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

    public Task<PickedSaveFile?> PickSaveFileAsync(string title = "Open Pokémon Save File (Gen I–VI)")
    {
        var activity = Platform.CurrentActivity;
        if (activity is null)
            return Task.FromResult<PickedSaveFile?>(null);

        _pendingPick?.TrySetResult(null);
        var tcs = new TaskCompletionSource<PickedSaveFile?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingPick = tcs;

        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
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

        try
        {
            string displayName = QueryDisplayName(activity, uri) ?? "save.sav";
            using var stream = activity.ContentResolver?.OpenInputStream(uri);
            if (stream is null)
            {
                tcs.TrySetException(new IOException("Could not open the selected save file stream."));
                return;
            }

            byte[] bytes = PokemonSaveService.ReadBoundedBytes(stream, PokemonSaveService.MaxSaveFileBytes, "save file");
            tcs.TrySetResult(new PickedSaveFile(displayName, bytes));
        }
        catch (Exception ex)
        {
            tcs.TrySetException(ex);
        }
    }

    private static string? QueryDisplayName(Context context, AndroidUri uri)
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

        return uri.LastPathSegment;
    }
}
