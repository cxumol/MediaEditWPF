[System.Reflection.Assembly]::LoadWithPartialName("PresentationFramework") | Out-Null
# Load the required WPF assembly
[System.Reflection.Assembly]::LoadWithPartialName("PresentationFramework") | Out-Null

function Import-Xaml-Simple {
    # 1. Read the XAML file into a single string
	$xamlString = Get-Content -Path "$PSScriptRoot\MainWindow.xaml" -Raw
	
    # 2. Remove the reference to the C# code-behind class
	$cleanedXaml = $xamlString -replace 'x:Class=".*?"'
	
    # 3. Parse the cleaned string directly to create the WPF object
	return [Windows.Markup.XamlReader]::Parse($cleanedXaml)
}
try {
    $Window = Import-Xaml-Simple
    # Show the window. Use ShowDialog() to make the script wait until the window is closed.
    $Window.ShowDialog() | Out-Null
}
catch {
    Write-Error "Failed to load XAML: $_"
}