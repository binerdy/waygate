using Windows.Storage.Pickers;

namespace Waygate.App.Services;

public static class Files
{
    public static async Task<(string Name, byte[] Bytes)?> PickPictureAsync()
    {
        var path = await PickAsync([".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp"], PickerLocationId.PicturesLibrary);
        return path is null ? null : (Path.GetFileNameWithoutExtension(path), await File.ReadAllBytesAsync(path));
    }

    public static async Task<string?> PickAsync(IReadOnlyList<string> extensions, PickerLocationId start = PickerLocationId.DocumentsLibrary)
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = start };
        foreach (var extension in extensions)
        {
            picker.FileTypeFilter.Add(extension);
        }

        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public static async Task<string?> PickTargetAsync(string name, string extension)
    {
        var picker = new FileSavePicker { SuggestedStartLocation = PickerLocationId.DocumentsLibrary, SuggestedFileName = name };
        picker.FileTypeChoices.Add(Tr("Waygate campaign"), [extension]);
        var file = await picker.PickSaveFileAsync();
        return file?.Path;
    }
}
