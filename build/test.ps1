param($Exe)
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
Add-Type @"
using System;using System.Runtime.InteropServices;public class M{[DllImport("user32.dll")]public static extern bool SetCursorPos(int x,int y);[DllImport("user32.dll")]public static extern void mouse_event(uint f,int x,int y,uint d,UIntPtr e);
[DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int c,uint f);[DllImport("user32.dll")]public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr SendMessageTimeout(IntPtr h,uint m,IntPtr w,string l,uint f,uint t,out IntPtr r);}
"@
New-Item -ItemType Directory -Force dist\test | Out-Null
"== goc"
function Shot($n){ $i=New-Object Drawing.Bitmap 1024,768; [Drawing.Graphics]::FromImage($i).CopyFromScreen(0,0,0,0,$i.Size); $i.Save("$pwd\dist\test\$n.png") }
$T='HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
Start-Process $Exe -ArgumentList '--tray'; Start-Process notepad; Start-Sleep 3
$n=(Get-Process notepad | ? MainWindowHandle -ne 0)[0].MainWindowHandle
foreach($m in 1,0){
  Set-ItemProperty $T EnableTransparency $m -Type DWord; $r=[IntPtr]::Zero; [void][M]::SendMessageTimeout([IntPtr]0xffff,0x1A,[IntPtr]::Zero,'ImmersiveColorSet',2,1000,[ref]$r); Start-Sleep 3
  [void][M]::SetWindowPos($n,[IntPtr]::Zero,200,150,500,300,0); [void][M]::SetForegroundWindow($n); Shot "$m-truoc"
  Start-Process $Exe -ArgumentList '--check'; Start-Sleep 2
  [void][M]::SetCursorPos(420,165); Start-Sleep -m 200; [M]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
  for($i=0;$i -lt 260;$i++){ [void][M]::SetCursorPos([int](420+180*[math]::Sin($i/15)),[int](300+140*[math]::Sin($i/22))); if($i -eq 130){Shot "$m-dang-keo"}; Start-Sleep -m 15 }
  [M]::mouse_event(4,0,0,0,[UIntPtr]::Zero); Start-Sleep 6; Shot "$m-sau"
  "#### trong suot = $m"; Get-Content "$env:APPDATA\M Bar\kiem-tra.txt" -Encoding UTF8
}
"PASS"
