param($Exe)
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Windows.Forms,System.Drawing
New-Item -ItemType Directory -Force dist\test | Out-Null
"== goc"
function Shot($n){ $b=[Windows.Forms.Screen]::PrimaryScreen.Bounds; $i=New-Object Drawing.Bitmap $b.Width,$b.Height; [Drawing.Graphics]::FromImage($i).CopyFromScreen(0,0,0,0,$i.Size); $i.Save("$pwd\dist\test\$n.png") }
function Btn($id){ $c=New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::AutomationIdProperty,$id)
  $w=[Windows.Automation.AutomationElement]::RootElement.FindFirst('Children',(New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty,'M Bar')))
  if($w){ $w.FindFirst('Descendants',$c) } }
function Click($b){ $b.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Ver { (Get-Item $Exe).VersionInfo.FileVersion }
"truoc: $(Ver)"
Start-Process $Exe; Start-Sleep 4
Click (Btn 'Upd'); Start-Sleep 5; Shot '1-co-ban-moi'
$i=Btn 'Install'; "nut: $($i.Current.Name)"; Click $i
for($k=0;$k -lt 40 -and (Ver) -notlike '1.0.0*';$k++){ Start-Sleep 1 }
Start-Sleep 5; "sau: $(Ver) ($k giay)"; "dang chay: $((Get-Process MBar -ErrorAction SilentlyContinue).Count)"
Click (Btn 'Upd'); Start-Sleep 5; Shot '2-latest'
if((Ver) -like '1.0.0*' -and (Get-Process MBar)){ 'PASS' } else { 'FAIL' }
