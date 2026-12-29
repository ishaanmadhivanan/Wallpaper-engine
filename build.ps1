New-Item -ItemType Directory -Force outputs | Out-Null
$f = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32manifest:Drift.manifest /win32icon:Drift.ico /out:outputs\Drift-1.7.exe /reference:System.Xaml.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:"$f\WPF\WindowsBase.dll" /reference:"$f\WPF\PresentationCore.dll" /reference:"$f\WPF\PresentationFramework.dll" /resource:ui.xaml,ui /unsafe Drift.cs Gpu.cs Composition.cs Workshop.cs Rig.cs MobileTexture.cs Mobile.cs /r:System.Web.Extensions.dll /r:System.Runtime.Serialization.dll



if ($LASTEXITCODE -ne 0) { throw "Compilation failed" }







