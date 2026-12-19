$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -Type Directory -Force bin | Out-Null
& $compiler /nologo /warnaserror /optimize+ /target:winexe /win32icon:src/RinTale.ico /platform:x64 /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.Xml.Linq.dll /lib:"$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:Microsoft.VisualBasic.dll /resource:src/RinTale.png,logo /resource:USER_GUIDE.md,guide /resource:IMPORT.md,import /resource:src/RenPy-LICENSE.txt,licenses /resource:src/demo-tests.rpy,demo-tests.rpy /out:bin/RinTale.exe (Get-ChildItem -LiteralPath src -Filter *.cs -File).FullName
if($LASTEXITCODE){throw 'Build failed'}

& $compiler /nologo /warnaserror /optimize+ /target:winexe /win32icon:src/RinTale.ico /platform:x64 /r:Microsoft.CSharp.dll /resource:bin/RinTale.exe,editor /out:bin/RinTale-Setup.exe src\Setup.txt
if($LASTEXITCODE){throw 'Setup failed'}

