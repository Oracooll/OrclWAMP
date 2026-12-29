# Render the real shell with sample data. Do not execute Loaded on operational
# pages such as the scheduled task editor or the WinGet updater.
param([ValidateSet("bg","en")][string]$Language='bg')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$asm=[Reflection.Assembly]::LoadFile((Resolve-Path bin/OrclWAMP.exe).Path)
$flags=[Reflection.BindingFlags]'NonPublic,Public,Instance'
$asm.GetType('OrclWAMP.Lang').GetField('Code').SetValue($null,$Language)
$t=$asm.GetType('OrclWAMP.ClassicWindow')
$mode=$asm.GetType('OrclWAMP.Theme').GetField('_mode',[Reflection.BindingFlags]'Static,NonPublic')
function Get-Control($name){return ,$t.GetField($name,$flags).GetValue($w)}
function Invoke-Shell($name,[object[]]$params){$t.GetMethod($name,$flags).Invoke($w,$params)}
function Save-Tab($name){
    $view=$w.Content
    $width=1220; $height=744
    $size=New-Object Windows.Size($width,$height)
    $view.Measure($size)
    $view.Arrange((New-Object Windows.Rect($size)))
    $view.UpdateLayout()
    $view.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
    $view.UpdateLayout()
    $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new(1525,930,120,120,[Windows.Media.PixelFormats]::Pbgra32)
    $dv=New-Object Windows.Media.DrawingVisual
    $dc=$dv.RenderOpen()
    $dc.DrawRectangle($w.Background,$null,(New-Object Windows.Rect($size)))
    $dc.Close()
    $bmp.Render($dv);$bmp.Render($view)
    $png=New-Object Windows.Media.Imaging.PngBitmapEncoder
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $stream=[IO.File]::Create((Join-Path (Resolve-Path bin).Path "$name-$theme-$Language.png"))
    try{$png.Save($stream)}finally{$stream.Dispose()}
    if((Get-Control 'ribbon').ActualHeight -gt 120){throw "Wrapped $name ribbon"}
    if((Get-Control 'activeTab').Body.ActualHeight -lt 500){throw "Clipped $name"}
    Write-Output "OK $name $theme $Language"
}
foreach($theme in 'Light','Dark'){
    $mode.SetValue($null,[Enum]::Parse($mode.FieldType,$theme))
    $w=[Activator]::CreateInstance($t,$flags,$null,[object[]]@($false),$null)
    $list=Get-Control 'apps'
    foreach($line in Get-Content "$PSScriptRoot/ClassicSample.txt" -Encoding UTF8){
        $a=[Activator]::CreateInstance($asm.GetType('OrclWAMP.AppEntry'))
        $parts=$line.Split('|')
        $a.Name=$parts[0];$a.Id=$parts[1];$a.Version=$parts[2];$a.Source='winget';$a.Selected=$parts.Count -eq 3
        if(!$a.Selected){$a.Note='Included with Windows'}
        $list.Add($a)
    }
    Invoke-Shell Display (,$list)
    Invoke-Shell Create
    function Add-Page($name){
        $type=$asm.GetType("OrclWAMP.$name")
        $page=[Activator]::CreateInstance($type,$true)
        function Field($key){return ,$type.GetField($key,$flags).GetValue($page)}
        if($name -eq 'BackupWindow'){
            foreach($key in 'source','destination'){(Field $key).Clear()}
            (Field retention).Text='7'
            (Field frequency).SelectedIndex=0
            (Field hour).SelectedIndex=20
            foreach($label in (Field page).Children){
                if($label -is [Windows.Controls.TextBlock] -and $label.Text -match '^(Saved schedule at opening|Записан график при отваряне|Last scheduled run|Последно изпълнение по график)'){
                    $label.Text=$Matches[1]+'   —'
                }
            }
        }
        if($name -eq 'ScheduleDialog'){
            (Field _day).SelectedIndex=6
            (Field _hour).SelectedIndex=12
            (Field _minute).SelectedIndex=0
            (Field _runtimes).IsChecked=$false
            (Field _on).IsChecked=$true
        }
        $view=$asm.GetType('OrclWAMP.ClassicDialog').GetMethod('Detach',$flags).Invoke($page,@($w))
        $title=Invoke-Shell TabTitle @($page)
        $null=Invoke-Shell AddTab @($title,$view,$page,$null)
    }
    Add-Page UpgradeWindow
    Invoke-Shell GoScanner
    Save-Tab Scanner
    Invoke-Shell Create
    Save-Tab Package
    foreach($name in 'Wizard','IntegrityWindow','BackupWindow','Diagnostics','ScheduleDialog'){
        $index=switch($name){'ScheduleDialog'{1} 'BackupWindow'{2} 'IntegrityWindow'{2} default{3}}
        $t.GetField('ribbonPage',$flags).SetValue($w,[int]$index)
        (Get-Control drawRibbon).Invoke()
        Add-Page $name
        Save-Tab $name
        if(!(Invoke-Shell CloseTab @((Get-Control activeTab)))){throw "Failed to close $name"}
    }
    $w.Close()
}
