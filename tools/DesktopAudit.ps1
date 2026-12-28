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
# Change theme in this test process only; never persist it.
$theme=$asm.GetType('OrclWAMP.Theme')
$mode=$theme.GetField('_mode',[Reflection.BindingFlags]'Static,NonPublic')
$mode.SetValue($null,[Enum]::Parse($mode.FieldType,$(if($Language -eq 'bg'){'Light'}else{'Dark'})))
foreach($type in 'Dashboard','Wizard','Diagnostics','AppsWindow','IntegrityWindow','BackupWindow','UpgradeWindow','ScheduleDialog','SearchForm'){
    $t=$asm.GetType("OrclWAMP.$type")
    if(!$t){continue}
    $w=[Activator]::CreateInstance($t,$true)
    if($type -eq 'Dashboard'){
        $w.Width=1050
        $w.Height=700
        $page=$t.GetField('page',$flags).GetValue($w)
        $device=$page.Children[1]
        $device.Text=$device.Text.Replace([Environment]::MachineName,'WORKSTATION')
        if($page.Children.Count -gt 7){throw 'Use a clean test profile for screenshots'}
    }
    if($type -eq 'BackupWindow'){
        foreach($key in 'source','destination'){
            $t.GetField($key,$flags).GetValue($w).Clear()
        }
    }
    Save-View $w $type
    if($type -eq 'Wizard'){
        foreach($i in 1,2,3,4,5,6,5,4,3,2,1,0){
            $t.GetField('step',$flags).SetValue($w,$i)
            $t.GetMethod('Draw',$flags).Invoke($w,@())
            if(!$w.Content){throw "step $i"}
        }
    }
    if($type -eq 'Dashboard'){
        foreach($m in 'Preferences','Home'){
            $t.GetMethod($m,$flags).Invoke($w,@())
            if(!$w.Content){throw $m}
        }
        $w.Width=720
        $w.Height=480
        $page.Children[1].Text=$page.Children[1].Text.Replace([Environment]::MachineName,'WORKSTATION')
        Save-View $w Compact
    }
    $w.Close()
    Write-Output "$type OK"
}
