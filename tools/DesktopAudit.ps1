param([string]$Exe='bin/OrclWAMP.exe',[string]$Output='bin',[string]$Language='en')
# Windows PowerShell -STA. Render actual controls without invoking scan, install or backup.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$asm=[Reflection.Assembly]::LoadFile((Resolve-Path $Exe).Path)
$flags=[Reflection.BindingFlags]'NonPublic,Public,Instance'
$asm.GetType('OrclWAMP.Lang').GetField('Code').SetValue($null,$Language)
function Save-View($window,$name){
    $view=$window.Content
    $size=New-Object Windows.Size($window.Width,$window.Height)
    $view.Measure($size)
    $view.Arrange((New-Object Windows.Rect($size)))
    $view.UpdateLayout()
    $bmp=New-Object Windows.Media.Imaging.RenderTargetBitmap($size.Width,$size.Height,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $dv=New-Object Windows.Media.DrawingVisual
    $dc=$dv.RenderOpen()
    $dc.DrawRectangle($window.Background,$null,(New-Object Windows.Rect($size)))
    $dc.Close()
    $bmp.Render($dv)
    $bmp.Render($view)
    $png=New-Object Windows.Media.Imaging.PngBitmapEncoder
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $stream=[IO.File]::Create((Join-Path (Resolve-Path $Output).Path "$name-$Language.png"))
    try{$png.Save($stream)}finally{$stream.Dispose()}
}
foreach($type in 'Dashboard','Wizard','Diagnostics'){
    $t=$asm.GetType("OrclWAMP.$type")
    if(!$t){continue}
    $w=[Activator]::CreateInstance($t,$true)
    Save-View $w $type
    if($type -eq 'Dashboard'){
        foreach($m in 'Preferences','Home'){
            $t.GetMethod($m,$flags).Invoke($w,@())
            if(!$w.Content){throw $m}
        }
        $w.Width=720
        $w.Height=480
        Save-View $w Compact
    }
    $w.Close()
    Write-Output "$type OK"
}
