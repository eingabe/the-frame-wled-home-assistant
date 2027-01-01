# Windows PowerShell, WPF. Kein Fernseher und kein MQTT für den Test erforderlich.
[CmdletBinding()]
param([switch]$Selbsttest,[switch]$NurLesen)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Net.Http
$ip='192.0.2.20'
$port=21324
$script:anzahl=270
$script:eigenerTest=[datetime]::MinValue
$script:letzteIP=''
[xml]$xaml=@'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Title="Frame Licht · LED-Test"
 Width="816" Height="734" WindowStartupLocation="CenterScreen" Background="#0A1420" Foreground="#F3F8FC"
 FontFamily="Segoe UI" FontSize="15" MinWidth="720" MinHeight="460">
 <Window.Resources>
  <Style TargetType="Button"><Setter Property="Margin" Value="0,6,12,6"/><Setter Property="Padding" Value="17,9"/><Setter Property="Background" Value="#79DCCB"/><Setter Property="Foreground" Value="#081629"/><Setter Property="BorderThickness" Value="0"/><Setter Property="FontWeight" Value="SemiBold"/></Style>
  <Style TargetType="TextBox"><Setter Property="Margin" Value="0,5,12,10"/><Setter Property="Padding" Value="8,6"/><Setter Property="Background" Value="#091422"/><Setter Property="Foreground" Value="#F7FAFF"/><Setter Property="BorderBrush" Value="#416078"/></Style>
  <Style TargetType="TextBlock"><Setter Property="TextWrapping" Value="Wrap"/></Style>
 </Window.Resources>
 <ScrollViewer VerticalScrollBarVisibility="Auto">
 <StackPanel Margin="28,22">
  <DockPanel><TextBlock VerticalAlignment="Center" FontSize="28" FontWeight="SemiBold">Frame Licht</TextBlock><TextBlock HorizontalAlignment="Right" VerticalAlignment="Center" Foreground="#8EDBFA">WLED   /   192.0.2.20</TextBlock></DockPanel>
  <TextBlock Margin="0,6,0,14" Foreground="#B4C9DB">Blick von vorne. Jeder Lichttest läuft fünf Sekunden. Danach übernimmt WLED wieder.</TextBlock>
  <Border Padding="18,12" Background="#122638" CornerRadius="12">
   <StackPanel>
    <TextBlock FontWeight="SemiBold" FontSize="18">1   Anfang und Laufrichtung finden</TextBlock>
    <TextBlock Foreground="#B4C9DB" Margin="0,5,0,4">Die erste LED leuchtet weiß, die fünf folgenden grün und die letzte rot. Für die Ecken kannst du jede LED einzeln anwählen.</TextBlock>
    <WrapPanel>
     <Button Name="Anfang">LED 0 markieren</Button>
     <TextBox Name="Index" Width="70" Text="0" Margin="6,6,8,6"/>
     <Button Name="Weniger">−1</Button><Button Name="Mehr">+1</Button>
     <Button Name="Einzeln">Eine LED testen</Button>
    </WrapPanel>
   </StackPanel>
  </Border>
  <Border Margin="0,12,0,10" Padding="18,12" Background="#122638" CornerRadius="12">
   <StackPanel>
    <TextBlock FontWeight="SemiBold" FontSize="18" Margin="0,0,0,8">2   Seiten zuordnen</TextBlock>
    <UniformGrid Columns="4">
     <StackPanel><TextBlock Foreground="#FF978B">Oben · Rot</TextBlock><TextBox Name="Oben" Text="86"/></StackPanel>
     <StackPanel><TextBlock Foreground="#94EBAC">Rechts · Grün</TextBlock><TextBox Name="Rechts" Text="49"/></StackPanel>
     <StackPanel><TextBlock Foreground="#8CB9FF">Unten · Blau</TextBlock><TextBox Name="Unten" Text="86"/></StackPanel>
     <StackPanel><TextBlock Foreground="#FDE086">Links · Gelb</TextBlock><TextBox Name="Links" Text="49"/></StackPanel>
    </UniformGrid>
    <UniformGrid Columns="3">
     <StackPanel><TextBlock>Bezugsecke</TextBlock><ComboBox Name="Ecke" Padding="8,6" Margin="0,5,12,0" SelectedIndex="0"><ComboBoxItem>Oben links</ComboBoxItem><ComboBoxItem>Oben rechts</ComboBoxItem><ComboBoxItem>Unten rechts</ComboBoxItem><ComboBoxItem>Unten links</ComboBoxItem></ComboBox></StackPanel>
     <StackPanel><TextBlock>Laufrichtung</TextBlock><ComboBox Name="Sinn" Padding="8,6" Margin="0,5,12,0" SelectedIndex="0"><ComboBoxItem>Im Uhrzeigersinn</ComboBoxItem><ComboBoxItem>Gegen den Uhrzeigersinn</ComboBoxItem></ComboBox></StackPanel>
     <StackPanel><TextBlock>Versatz ab Ecke</TextBlock><TextBox Name="Versatz" Text="0"/></StackPanel>
    </UniformGrid>
    <TextBlock Name="Summe" Margin="0,3" Foreground="#BCDAED"/>
    <WrapPanel><Button Name="Seiten">Vier Seiten testen</Button><Button Name="Speichern" Background="#C3D9ED">Werte als Text speichern</Button></WrapPanel>
   </StackPanel>
  </Border>
  <DockPanel><Button Name="Pruefen" DockPanel.Dock="Right" Background="#C3D9ED">WLED prüfen</Button><TextBlock Name="Status" VerticalAlignment="Center" Foreground="#F7D694">Bereit. Die Seitenzahlen sind Startwerte. „WLED prüfen“ liest nur die Einstellungen.</TextBlock></DockPanel>
  <TextBlock Foreground="#91AFC9" Margin="0,6,0,0">Die Tests verändern keine WLED-Einstellungen. Ein Hardware-Vorlauf in WLED zählt nicht zum Versatz.</TextBlock>
 </StackPanel>
 </ScrollViewer>
</Window>
'@
$window=[Windows.Markup.XamlReader]::Load([Xml.XmlNodeReader]::new($xaml))
$ui=@{}
foreach($item in $xaml.SelectNodes('//*[@Name]')) {$ui[$item.Name]=$window.FindName($item.Name)}
function Read-IndexWert([string]$feld,[int]$max=490) {
    $text=$ui[$feld].Text
    if ($text -notmatch '^\d{1,3}$' -or [int]$text -gt $max) {throw "$feld muss zwischen 0 und $max liegen."}
    return [int]$text
}
function Get-Aufteilung {
    $o=Read-IndexWert Oben
    $r=Read-IndexWert Rechts
    $u=Read-IndexWert Unten
    $l=Read-IndexWert Links
    $n=$o+$r+$u+$l
    if($n -lt 1 -or $n -gt 490){throw 'Insgesamt 1 bis 490 LEDs eintragen.'}
    $shift=Read-IndexWert Versatz ($n-1)
    $start=@(0,$o,($o+$r),($o+$r+$u))[$ui.Ecke.SelectedIndex]
    $step=1
    if($ui.Sinn.SelectedIndex -eq 1){$step=-1;$start--}
    $start=($n*2+$start+$step*$shift)%$n
    [pscustomobject]@{N=$n;O=$o;R=$r;U=$u;L=$l;Start=$start;Step=$step;Versatz=$shift}
}
function New-Testmuster([string]$typ) {
    $n=$script:anzahl
    [byte[]]$data=New-Object byte[] (2+3*$n)
    $data[0]=2; $data[1]=5
    if ($typ -eq 'einzeln') {
        $p=2+3*(Read-IndexWert Index ($n-1))
        $data[$p]=$data[($p+1)]=$data[($p+2)]=100
    } elseif ($typ -eq 'anfang') {
        $data[2]=$data[3]=$data[4]=100
        for($i=1;$i -lt [Math]::Min(6,$n);$i++){$data[(3+3*$i)]=80}
        if ($n -gt 6){$data[(2+3*($n-1))]=80}
    } elseif ($typ -eq 'seiten') {
        $a=Get-Aufteilung
        if ($a.N -ne $n){throw "Die Summe $($a.N) stimmt nicht mit WLED ($n) überein."}
        for($i=0;$i -lt $n;$i++){
            $zone=($n+$a.Start+$a.Step*$i)%$n
            $p=2+3*$i
            if ($zone -lt $a.O){$data[$p]=65}
            elseif ($zone -lt ($a.O+$a.R)){$data[($p+1)]=65}
            elseif ($zone -lt ($n-$a.L)){$data[($p+2)]=65}
            else {$data[$p]=$data[($p+1)]=55}
        }
    } else {throw 'Unbekanntes Muster.'}
    return ,$data
}
function Read-WledDaten([string]$teil) {
    $handler=[Net.Http.HttpClientHandler]::new()
    $handler.UseProxy=$false; $handler.AllowAutoRedirect=$false
    $http=[Net.Http.HttpClient]::new($handler)
    try{
        $http.Timeout=[timespan]::FromSeconds(3)
        $raw=$http.GetStringAsync("http://$ip/json/$teil").GetAwaiter().GetResult()
        return ($raw|ConvertFrom-Json)
    }finally{$http.Dispose()}
}
function Test-Ziel {
    $info=Read-WledDaten info
    if ($info.brand -ne 'WLED' -or $info.udpport -ne $port -or $info.leds.count -lt 1 -or $info.leds.count -gt 490) {throw 'WLED-Ziel, UDP-Port oder Anzahl prüfen.'}
    $script:anzahl=[int]$info.leds.count
    return $info
}
function Send-Testmuster([string]$typ) {
    try {
        $info=Test-Ziel
        if ($info.live -and ($info.lip -ne $script:letzteIP -or [datetime]::UtcNow -gt $script:eigenerTest)) {throw 'Eine andere Echtzeitquelle ist aktiv. Bitte zuerst beenden.'}
        $data=New-Testmuster $typ
        $udp=[Net.Sockets.UdpClient]::new()
        try {
            $udp.Connect($ip,$port)
            $script:letzteIP=$udp.Client.LocalEndPoint.Address.ToString()
            [void]$udp.Send($data,$data.Length)
            $script:eigenerTest=[datetime]::UtcNow.AddSeconds(6)
        }finally{$udp.Dispose()}
        $ui.Status.Text="Gesendet · $typ · fünf Sekunden. Vergleiche die LEDs am Streifen."
    } catch { $ui.Status.Text=$_.Exception.Message }
}
function Show-Summe {
    try { $a=Get-Aufteilung; $ui.Summe.Text="Summe $($a.N) LEDs    /    LED 0 liegt an Umfangsposition $($a.Start) ab oben links im Uhrzeigersinn." }
    catch { $ui.Summe.Text=$_.Exception.Message }
}
function Show-Controller {
    $info=Test-Ziel
    $hw=(Read-WledDaten cfg).hw.led.ins[0]
    $ui.Status.Text="$($info.name) · $script:anzahl LEDs · WLED überspringt $($hw.skip) am Ausgang · Live $($info.live)"
}
foreach ($name in @('Oben','Rechts','Unten','Links','Versatz')){$ui[$name].Add_TextChanged({Show-Summe})}
foreach ($name in @('Ecke','Sinn')){$ui[$name].Add_SelectionChanged({Show-Summe})}
$ui.Pruefen.Add_Click({try{Show-Controller}catch{$ui.Status.Text=$_.Exception.Message}})
$ui.Anfang.Add_Click({Send-Testmuster anfang})
$ui.Einzeln.Add_Click({Send-Testmuster einzeln})
$ui.Seiten.Add_Click({Send-Testmuster seiten})
$ui.Mehr.Add_Click({try{$ui.Index.Text=[string]([Math]::Min(($script:anzahl-1),((Read-IndexWert Index)+1))); Send-Testmuster einzeln}catch{$ui.Status.Text=$_.Exception.Message}})
$ui.Weniger.Add_Click({try{$ui.Index.Text=[string]([Math]::Max(0,((Read-IndexWert Index)-1))); Send-Testmuster einzeln}catch{$ui.Status.Text=$_.Exception.Message}})
$ui.Speichern.Add_Click({
    try {
        $a=Get-Aufteilung
        $dialog=[Microsoft.Win32.SaveFileDialog]::new()
        $dialog.FileName='Frame-Licht-Aufteilung.txt'
        $dialog.Filter='Textdatei (*.txt)|*.txt'
        if ($dialog.ShowDialog($window)) {
            @('Frame Licht · Ansicht von vorne', "Oben $($a.O) · rechts $($a.R) · unten $($a.U) · links $($a.L)","Bezugsecke $($ui.Ecke.SelectedItem.Content)",$ui.Sinn.SelectedItem.Content,"Versatz $($a.Versatz) · insgesamt $($a.N)") | Set-Content -LiteralPath $dialog.FileName -Encoding UTF8
            $ui.Status.Text='Werte gespeichert. In Frame Licht unter WLED und LED-Streifen eintragen.'
        }
    } catch {$ui.Status.Text=$_.Exception.Message}
})
Show-Summe
if ($Selbsttest) {
    $bytes=New-Testmuster seiten
    if ($bytes.Length -ne 812 -or $bytes[2] -ne 65 -or $bytes[261] -ne 65 -or $bytes[409] -ne 65 -or $bytes[665] -ne 55){throw 'Fehler im Seitentest.'}
    $ui.Sinn.SelectedIndex=1
    if ((Get-Aufteilung).Start -ne 269){throw 'Richtung prüfen.'}
    $ui.Ecke.SelectedIndex=2; $ui.Versatz.Text='33'
    if ((Get-Aufteilung).Start -ne 101){throw 'Versatz prüfen.'}
    $ui.Index.Text='269'
    if ((New-Testmuster einzeln)[811] -ne 100 -or (New-Testmuster anfang)[809] -ne 80){throw 'Endpunkt prüfen.'}
    $window.Measure([Windows.Size]::new(816,734))
    Write-Output 'OK · Fenster, Richtung, Versatz und drei Testmuster.'
} elseif ($NurLesen) {Show-Controller; Write-Output $ui.Status.Text}
else {[void]$window.ShowDialog()}
