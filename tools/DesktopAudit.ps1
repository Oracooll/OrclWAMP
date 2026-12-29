param([string]$Exe='bin/OrclWAMP.exe',[string]$Output='bin',
      [ValidateSet('en','bg')][string]$Language='en',
      [ValidateSet('Light','Dark')][string]$Appearance)
# Windows PowerShell -STA. Render actual controls without invoking scan, install or backup.
$ErrorActionPreference='Stop'
if(!$Appearance){$Appearance=if($Language -eq 'bg'){'Light'}else{'Dark'}}
if(!(Test-Path -LiteralPath $Output -PathType Container)){
    [void](New-Item -ItemType Directory -Path $Output -Force)
}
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
$mode.SetValue($null,[Enum]::Parse($mode.FieldType,$Appearance,$true))
$baseDialog=$asm.GetType('OrclWAMP.ClassicDialog')
function Test-DialogPalette($window){
    if(!$baseDialog){return} # Allow older executables to keep their original audit.
    if(!$baseDialog.IsInstanceOfType($window)){
        Write-Output "$($window.GetType().Name) has separate styling"
        return
    }
    $apply=$baseDialog.GetMethod('ApplyPalette',$flags)
    if(!$apply){throw 'Missing ClassicDialog.ApplyPalette'}
    $original=$mode.GetValue($null)
    $opposite=if($Appearance -eq 'Dark'){'Light'}else{'Dark'}
    $start=$window.Background.Color
    try {
        foreach($variant in @($opposite,$Appearance)){
            $mode.SetValue($null,[Enum]::Parse($mode.FieldType,$variant,$true))
            $apply.Invoke($window,@())
            $window.Content.UpdateLayout()
            $bindings=@{CanvasBrush='Back';Field='Surface';Ink='Text'}
            foreach($key in $bindings.Keys){
                $expected=$theme.GetProperty($bindings[$key]).GetValue($null,$null)
                $actual=$window.Resources[$key].Color
                if(!$actual -or $actual.R -ne $expected.R -or $actual.G -ne $expected.G -or $actual.B -ne $expected.B){
                    throw "$($window.GetType().Name) $variant palette mismatch for $key"
                }
            }
            if(!$window.Background.Color.Equals($window.Resources['CanvasBrush'].Color) -or
                !$window.Foreground.Color.Equals($window.Resources['Ink'].Color) -or
                $window.Background.Color.Equals($start) -ne ($variant -eq $Appearance)){
                throw "$($window.GetType().Name) did not switch to $variant"
            }
        }
    } finally {
        $mode.SetValue($null,$original)
        $apply.Invoke($window,@())
    }
    Write-Output "$($window.GetType().Name) $Appearance -> $opposite -> $Appearance OK"
}
function Clear-PrivateLabels($panel){
    # Strip paths from previous results and recent-file buttons without changing preferences.
    foreach($child in @($panel.Children)){
        if($child -is [Windows.Controls.TextBlock]){
            $child.Text=$child.Text.Replace([Environment]::MachineName,'WORKSTATION')
            if($child.Text -match '(?:[A-Za-z]:[\\/]|\\\\)'){$child.Text=''}
        }
        if($child -is [Windows.Controls.Button] -and $child.Content -is [Windows.Controls.TextBlock] -and
           $child.Content.Text -match '(?:[A-Za-z]:[\\/]|\\\\)'){$child.Visibility='Collapsed'}
    }
}
foreach($type in 'Dashboard','Wizard','Diagnostics','AppsWindow','IntegrityWindow','BackupWindow','UpgradeWindow','ScheduleDialog','SearchForm'){
    $t=$asm.GetType("OrclWAMP.$type")
    if(!$t){throw "Missing window $type"}
    $w=[Activator]::CreateInstance($t,$true)
    if($type -eq 'Dashboard'){
        $w.Width=1050
        $w.Height=700
        $page=$t.GetField('page',$flags).GetValue($w)
        Clear-PrivateLabels $page
    }
    if($type -eq 'BackupWindow'){
        foreach($key in 'source','destination'){
            $t.GetField($key,$flags).GetValue($w).Clear()
        }
        $backupPage=$t.GetField('page',$flags).GetValue($w)
        $last=$asm.GetType('OrclWAMP.AppSettings').GetMethod('Get').Invoke($null,@('SnapshotResult'))
        if($last){
            foreach($line in $backupPage.Children){
                if($line -is [Windows.Controls.TextBlock]){$line.Text=$line.Text.Replace($last,'-')}
            }
        }
        Clear-PrivateLabels $backupPage
    }
    if($type -eq 'ScheduleDialog'){
        # A local example only. Never invoke Loaded, LoadCurrent or Save.
        $t.GetField('_day',$flags).GetValue($w).SelectedIndex=6
        $t.GetField('_hour',$flags).GetValue($w).SelectedIndex=12
        $t.GetField('_minute',$flags).GetValue($w).SelectedIndex=0
        $t.GetField('_runtimes',$flags).GetValue($w).IsChecked=$false
        $t.GetField('_on',$flags).GetValue($w).IsChecked=$true
    }
    Save-View $w $type
    Test-DialogPalette $w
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
        Clear-PrivateLabels $page
        Save-View $w Compact
    }
    $w.Close()
    Write-Output "$type OK"
}
