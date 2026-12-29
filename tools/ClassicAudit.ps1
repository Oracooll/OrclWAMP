param([string]$Language='bg')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$asm=[Reflection.Assembly]::LoadFile((Resolve-Path bin/OrclWAMP.exe).Path)
$flags=[Reflection.BindingFlags]'NonPublic,Public,Instance'
$asm.GetType('OrclWAMP.Lang').GetField('Code').SetValue($null,$Language)
$t=$asm.GetType('OrclWAMP.ClassicWindow')
$mode=$asm.GetType('OrclWAMP.Theme').GetField('_mode',[Reflection.BindingFlags]'Static,NonPublic')
function Get-Control($name){return ,$t.GetField($name,$flags).GetValue($w)}
function Invoke-WindowMethod($name,[object[]]$params){$t.GetMethod($name,$flags).Invoke($w,$params)}
function Test-Condition($ok,$label){if(!$ok){throw $label};Write-Output "OK $label"}
function Save-Scanner($name,$width,$height,$dpi){
    $view=$w.Content
    $size=New-Object Windows.Size($width,$height)
    $view.Measure($size)
    $view.Arrange((New-Object Windows.Rect($size)))
    $view.UpdateLayout()
    $view.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
    $view.UpdateLayout()
    $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]($width*$dpi/96),[int]($height*$dpi/96),$dpi,$dpi,[Windows.Media.PixelFormats]::Pbgra32)
    $dv=New-Object Windows.Media.DrawingVisual
    $dc=$dv.RenderOpen()
    $dc.DrawRectangle($w.Background,$null,(New-Object Windows.Rect($size)))
    $dc.Close()
    $bmp.Render($dv)
    $bmp.Render($view)
    $png=New-Object Windows.Media.Imaging.PngBitmapEncoder
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $stream=[IO.File]::Create((Join-Path (Resolve-Path bin).Path "$name-$Language.png"))
    try{$png.Save($stream)}finally{$stream.Dispose()}
    Test-Condition ((Get-Control 'table').ActualHeight -ge 140) "$name table"
}
foreach($theme in 'Light','Dark'){
    $mode.SetValue($null,[Enum]::Parse($mode.FieldType,$theme))
    $w=[Activator]::CreateInstance($t,$flags,$null,[object[]]@($false),$null)
    $list=Get-Control 'apps'
    foreach($line in Get-Content "$PSScriptRoot/ClassicSample.txt" -Encoding UTF8){
        $a=[Activator]::CreateInstance($asm.GetType('OrclWAMP.AppEntry'))
        $parts=$line.Split('|')
        $a.Name=$parts[0];$a.Id=$parts[1];$a.Version=$parts[2];$a.Source='winget';$a.Selected=$parts.Count -eq 3
        if(!$a.Selected){$a.Note='Included with Windows';if($a.Name -like '*Runtime*'){$a.Note='Runtime – installed automatically when needed'}}
        $list.Add($a)
    }
    $t.GetMethod('Display',$flags).Invoke($w,(,$list))
    Save-Scanner "Scanner-$theme" 1220 744 120
    $grid=Get-Control 'table'
    $first=$grid.ItemContainerGenerator.ContainerFromIndex(0)
    function Find-Tick($el){
        if($el -is [Windows.Controls.CheckBox]){return $el}
        for($i=0;$i -lt [Windows.Media.VisualTreeHelper]::GetChildrenCount($el);$i++){
            $hit=Find-Tick ([Windows.Media.VisualTreeHelper]::GetChild($el,$i))
            if($hit){return $hit}
        }
    }
    $tick=Find-Tick $first
    Test-Condition ($null -ne $tick) 'realized checkbox'
    $tick.SetCurrentValue([Windows.Controls.Primitives.ToggleButton]::IsCheckedProperty,$false)
    Test-Condition (!$list[0].Selected) 'checkbox writes through to package model'
    $tick.SetCurrentValue([Windows.Controls.Primitives.ToggleButton]::IsCheckedProperty,$true)
    Save-Scanner "Small-$theme" 790 580 96
    $grid=Get-Control 'table'
    $query=Get-Control 'search'
    $chooser=Get-Control 'view'
    $query.Text='Git.Git'
    Test-Condition ($grid.Items.Count -eq 1) 'filter by package ID'
    Invoke-WindowMethod 'Mark' @($false)
    Test-Condition (!$grid.Items[0].Selected) 'uncheck visible'
    $query.Text=''
    Test-Condition ($grid.Items.Count -eq 23 -and $grid.Items[0].Selected) 'hidden choices preserved'
    $grid.Items.SortDescriptions.Add([ComponentModel.SortDescription]::new('Name',[ComponentModel.ListSortDirection]::Descending))
    Invoke-WindowMethod 'Refresh' @()
    Test-Condition ($grid.Items[0].Name -eq 'VLC media player') 'sort retained'
    $chooser.SelectedIndex=1
    Test-Condition ($grid.Items.Count -eq 0) 'manual filter'
    $manual=[Activator]::CreateInstance($asm.GetType('OrclWAMP.AppEntry'))
    $manual.Name='Manual sample';$manual.Category=2;$manual.Selected=$true
    $list.Add($manual)
    $driver=$manual.Copy();$driver.Name='Driver';$driver.Category=3;$driver.Selected=$false
    $list.Add($driver)
    Invoke-WindowMethod 'Refresh' @()
    Test-Condition ($grid.Items.Count -eq 1) 'system hidden'
    (Get-Control 'system').IsChecked=$true
    Invoke-WindowMethod 'Refresh' @()
    Test-Condition ($grid.Items.Count -eq 2) 'system visible'
    foreach($name in 'restart','pin','admin'){(Get-Control $name).IsChecked=$true}
    (Get-Control 'timeout').Text='120'
    $m=Invoke-WindowMethod 'Build' @()
    Test-Condition ($m.Packages.Count -eq 18 -and $m.ManualApps.Count -eq 1 -and $m.PinVersions -and $m.RestartWhenDone -and $m.RequestAdmin -and $m.TimeoutMinutes -eq 120) 'manifest options and selection'
    $opt=Invoke-WindowMethod 'Selection' @()
    $wizard=[Activator]::CreateInstance($asm.GetType('OrclWAMP.Wizard'),$flags,$null,[object[]]@($list,$m,$opt),$null)
    $wizardApps=$wizard.GetType().GetField('apps',$flags).GetValue($wizard)
    Test-Condition ($wizardApps.Count -eq $list.Count -and ![object]::ReferenceEquals($wizardApps[0],$list[0])) 'assistant choices isolated'
    Test-Condition ($wizard.GetType().GetField('minutes',$flags).GetValue($wizard) -eq 120) 'assistant timeout'
    $wizard.Close()
    Invoke-WindowMethod 'ApplyProfile' @($m)
    Test-Condition ($grid.Items.Count -eq 19) 'profile reload'
    Invoke-WindowMethod 'PaintWindow' @()
    Invoke-WindowMethod 'PaintWindow' @()
    Test-Condition ($grid.Items.Count -eq 19 -and (Get-Control 'timeout').Text -eq '120') 'rebuild retains choices'
    (Get-Control 'timeout').Text='241'
    $refused=$false
    try{Invoke-WindowMethod 'Build' @() | Out-Null}catch{$refused=$true}
    Test-Condition $refused 'invalid timeout rejected'
    $w.Close()
}
