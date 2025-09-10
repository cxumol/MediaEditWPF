// ViewModels/ConcatViewModel.cs
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaEditWPF.Models;

namespace MediaEditWPF.ViewModels;

public partial class ConcatViewModel : ViewModelBase, IScenarioViewModel
{
    public event Action? ParametersChanged;
    public event Action? PauseRequested;
    public event ReviewMessageRequestedEventHandler? ReviewMessageRequested;
    
    [ObservableProperty]
    private ConcatMethod _selectedConcatMethod = ConcatMethod.Protocol;

    partial void OnSelectedConcatMethodChanged(ConcatMethod value)
    {
        ParametersChanged?.Invoke();
    }
    
    public string GenerateCommands(ObservableCollection<MediaFile> mediaFiles, ApplicationSettings settings)
    {
        if (mediaFiles.Count < 2) return "# INFO: At least two media files are required for concatenation.";

        var firstFile = mediaFiles.First();
        var directory = Path.GetDirectoryName(firstFile.FilePath) ?? ".";
        var fileName = Path.GetFileNameWithoutExtension(firstFile.FilePath);
        var extension = Path.GetExtension(firstFile.FilePath);
        var outputPath = Path.Combine(directory, $"{fileName}.merged{extension}");
        
        var ffmpegExecutable = $"\"{settings.FfmpegPath}\"";

        if (SelectedConcatMethod == ConcatMethod.Protocol)
        {
            // Pass 1: Convert all to intermediate .ts files
            var sb = new StringBuilder();
            var tempFilePaths = new List<string>();
            var tempDir = settings.TempFolderPath;
            Directory.CreateDirectory(tempDir);
            var fileUniqueId = Guid.NewGuid().ToString("N")[..8];

            for (int i = 0; i < mediaFiles.Count; i++)
            {
                var file = mediaFiles[i];
                var tempPath = Path.Combine(tempDir, $"_mediaedit_{fileUniqueId}_{i}.ts");
                tempFilePaths.Add(tempPath);
                // Command to convert to transport stream. -c copy is fast but might fail if codecs differ significantly.
                // -bsf:a aac_adtstoasc is often needed for audio in mp4 containers.
                sb.AppendLine($"{ffmpegExecutable} -y -i \"{file.FilePath}\" -c copy -bsf:a aac_adtstoasc -f mpegts \"{tempPath}\"");
            }
            
            // Pass 2: Concatenate .ts files
            var concatString = string.Join("|", tempFilePaths);
            sb.AppendLine($"{ffmpegExecutable} -y -i \"concat:{concatString}\" -c copy \"{outputPath}\"");

            // Pass 3: Cleanup
            if (settings.ClearTempPolicy == TempFileClearPolicy.AfterTask)
            {
                foreach (var tempFile in tempFilePaths)
                {
                    sb.AppendLine($"cmd /c del \"{Path.GetFullPath(tempFile)}\"");
                }
            }

            return sb.ToString();
        }
        else // Concat Demuxer
        {
            var sb = new StringBuilder();
            var tempDir = settings.TempFolderPath;
            Directory.CreateDirectory(tempDir);
            var fileUniqueId = Guid.NewGuid().ToString("N")[..8];
            var fileListPath = Path.Combine(tempDir, $"_mediaedit_list_{fileUniqueId}.txt");

            var fileListContent = string.Join(Environment.NewLine, mediaFiles.Select(f => $"file '{f.FilePath}'"));
            try 
            {
                File.WriteAllText(fileListPath, fileListContent, new UTF8Encoding(false) ); // Encoding.UTF8 if with BOM
            }
            catch (Exception e) 
            {
                return $"# ERROR: Could not write temporary file list: {e.Message}";
            }

            sb.AppendLine($"{ffmpegExecutable} -y -f concat -safe 0 -i \"{fileListPath}\" -c copy \"{outputPath}\"");
            
            if (settings.ClearTempPolicy == TempFileClearPolicy.AfterTask) sb.AppendLine($"cmd /c del \"{Path.GetFullPath(fileListPath)}\"");

            return sb.ToString();
        }
    }
}