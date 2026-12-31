# Chạy app thật trên taskbar thật, ghi lại vị trí và ảnh chụp màn hình
param($Exe)
Add-Type -AssemblyName System.Windows.Forms,System.Drawing,UIAutomationClient,UIAutomationTypes
Add-Type @"
using System;using System.Text;using System.Collections.Generic;using System.Runtime.InteropServices;
public class W{[StructLayout(LayoutKind.Sequential)]public struct R{public int L,T,Rt,B;}
[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindow(string c,string n);
[DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);
[DllImport("user32.dll")]public static extern bool IsWindowVisible(IntPtr h);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int n);
[DllImport("user32.dll")]public static extern void keybd_event(byte k,byte s,uint f,UIntPtr e);
delegate bool P(IntPtr h,IntPtr l);[DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr h,P p,IntPtr l);
public static string Dump(){var o=new StringBuilder();EnumChildWindows(FindWindow("Shell_TrayWnd",null),(h,l)=>{var s=new StringBuilder(99);GetClassName(h,s,99);R r;GetWindowRect(h,out r);if(IsWindowVisible(h))o.AppendLine(s+" x="+r.L+" w="+(r.Rt-r.L));return true;},IntPtr.Zero);return o.ToString();}
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);[DllImport("user32.dll")]static extern bool EnumWindows(P p,IntPtr l);[DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int a,out int v,int s);[DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int c,uint f);[DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int p);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr p,IntPtr a,string c,string n);
public static string Core(int dx){var o=new StringBuilder();IntPtr h=IntPtr.Zero;while((h=FindWindowEx(IntPtr.Zero,h,"Windows.UI.Core.CoreWindow",null))!=IntPtr.Zero){int c;DwmGetWindowAttribute(h,14,out c,4);var t=new StringBuilder(99);GetWindowText(h,t,99);R r;GetWindowRect(h,out r);string m="";if(dx!=0&&c==0)m=" move="+SetWindowPos(h,IntPtr.Zero,r.L+dx,r.T,0,0,0x15)+" err="+Marshal.GetLastWin32Error();o.AppendLine("  core "+t+" cloak="+c+" vis="+IsWindowVisible(h)+" "+r.L+","+r.T+","+r.Rt+","+r.B+m);}return o.ToString();}
[DllImport("user32.dll")]static extern int GetWindowRgnBox(IntPtr h,out R r);
public static string Rgn(){R r;int k=GetWindowRgnBox(FindWindow("Shell_TrayWnd",null),out r);return k==0?"none":r.L+"-"+r.Rt;}
public static int X(string c){int x=-9999;EnumChildWindows(FindWindow("Shell_TrayWnd",null),(h,l)=>{var s=new StringBuilder(99);GetClassName(h,s,99);if(s.ToString()==c){R r;GetWindowRect(h,out r);x=r.L;}return true;},IntPtr.Zero);return x;}}
"@
New-Item -ItemType Directory -Force dist\test | Out-Null
$script:n=0
function Shot($name){ $b=[System.Windows.Forms.Screen]::PrimaryScreen.Bounds; $i=New-Object Drawing.Bitmap $b.Width,$b.Height
  $g=[Drawing.Graphics]::FromImage($i); $g.CopyFromScreen(0,0,0,0,$i.Size); $script:n++; if($name -notin 'goc','thoat'){ $z=[W]::Rgn().Split('-'); if($z.Count -eq 2){ foreach($x in ([int]$z[0]-6),([int]$z[1]+5)){ if($x -ge 0 -and $x -lt $b.Width){
    $a=$i.GetPixel($x,$b.Height-34); $c=$i.GetPixel($x,$b.Height-3); $u=$i.GetPixel($x,$b.Height-46); $d=[math]::Abs($a.R-$u.R)+[math]::Abs($a.G-$u.G)+[math]::Abs($a.B-$u.B); $s2=[math]::Abs($c.R-$u.R)+[math]::Abs($c.G-$u.G)+[math]::Abs($c.B-$u.B); "ngoai vung x=$x day thanh lech so voi phia tren: $s2" } } } }
  $i.Save("$pwd\dist\test\$($script:n)-$name.png"); "== $name"; "vung nen: $([W]::Rgn())"; [W]::Dump() }
$S="$env:APPDATA\M Bar\settings.json"
Get-Process msedge,ServerManager -ErrorAction SilentlyContinue | Stop-Process -Force
Shot 'goc'
$p=Start-Process $Exe -ArgumentList '--tray' -PassThru; Start-Sleep 4; Shot 'chay'
$rg=[W]::Rgn(); $x0=[W]::X('TrayNotifyWnd'); $s0=[W]::X('Start')
Start-Process notepad; Start-Process charmap; Start-Process explorer C:\; Start-Sleep 4; Shot 'mo-them-app'
$jit=@{}; $sw=[Diagnostics.Stopwatch]::StartNew(); while($sw.ElapsedMilliseconds -lt 5000){ $jit["$([W]::X('Start'))/$([W]::X('TrayNotifyWnd'))"]++; Start-Sleep -Milliseconds 5 }
"== do on dinh 5 giay"; $jit | Format-Table -AutoSize | Out-String
$sx=[W]::X('Start')
[W]::keybd_event(0x5B,0,0,[UIntPtr]::Zero);[W]::keybd_event(0x5B,0,2,[UIntPtr]::Zero); Start-Sleep 3; Shot 'start-menu'
$core=[W]::Core(0); $core
$mx=if($core -match 'core Start cloak=0 vis=True (-?\d+),'){[int]$matches[1]}; $menuOk=[math]::Abs($mx-188) -le 3; "menu start x=$mx, can giua 188: $menuOk"
[W]::keybd_event(0x1B,0,0,[UIntPtr]::Zero);[W]::keybd_event(0x1B,0,2,[UIntPtr]::Zero); Start-Sleep 1
[W]::keybd_event(0x5B,0,0,[UIntPtr]::Zero);[W]::keybd_event(0x53,0,0,[UIntPtr]::Zero);[W]::keybd_event(0x53,0,2,[UIntPtr]::Zero);[W]::keybd_event(0x5B,0,2,[UIntPtr]::Zero); Start-Sleep 3; Shot 'search'; [W]::Core(0)
[W]::keybd_event(0x1B,0,0,[UIntPtr]::Zero);[W]::keybd_event(0x1B,0,2,[UIntPtr]::Zero); Start-Sleep 1
Start-Process $Exe; Start-Sleep 4; Shot 'cua-so'
$p.Refresh(); $c0=$p.TotalProcessorTime.TotalMilliseconds; Start-Sleep 10; $p.Refresh()
"CPU: $([math]::Round(($p.TotalProcessorTime.TotalMilliseconds-$c0)/100,2))% cua 1 nhan; RAM rieng: $([math]::Round($p.PrivateMemorySize64/1MB)) MB; alive=$(-not $p.HasExited)"
Start-Process notepad -WindowStyle Maximized; Start-Sleep 3; Shot 'phong-to'
$null=(Start-Process $Exe -ArgumentList '--quit' -PassThru).WaitForExit(15000); Start-Sleep 2; Shot 'thoat'
"exit=$($p.HasExited)"; Get-Content $S; Get-Content "$env:APPDATA\M Bar\log.txt" -Encoding UTF8
$rg1=[W]::Rgn(); $e0=[W]::X('Start'); $t0=[W]::X('TrayNotifyWnd'); $dead=$p.HasExited
$j=Get-Content $S -Raw | ConvertFrom-Json; $j.Blur=$true; $j.CenterTray=$false; $j.MenuCenter=$false; $j.Color='#1C3A6E'; $j | ConvertTo-Json | Set-Content $S
Stop-Process -Name notepad -Force; $p2=Start-Process $Exe -ArgumentList '--tray' -PassThru; Start-Sleep 3; Shot 'kinh-mo-tray-goc'
[W]::keybd_event(0x5B,0,0,[UIntPtr]::Zero);[W]::keybd_event(0x5B,0,2,[UIntPtr]::Zero); Start-Sleep 3; Shot 'start-theo-nut'
$core=[W]::Core(0); $mx=if($core -match 'core Start cloak=0 vis=True (-?\d+),'){[int]$matches[1]}; $bx=[int]([W]::Rgn().Split('-')[0])+8; if($mx -ne $bx){$menuOk=$false}; "menu start x=$mx, theo nut $bx"
[W]::keybd_event(0x1B,0,0,[UIntPtr]::Zero);[W]::keybd_event(0x1B,0,2,[UIntPtr]::Zero); Start-Sleep 1
Stop-Process -Name explorer -Force; Start-Sleep 8; Shot 'explorer-khoi-dong-lai'; "song=$(-not $p2.HasExited)"
$null=(Start-Process $Exe -ArgumentList '--quit' -PassThru).WaitForExit(15000)
Start-Sleep 1; [W]::keybd_event(0x5B,0,0,[UIntPtr]::Zero);[W]::keybd_event(0x5B,0,2,[UIntPtr]::Zero); Start-Sleep 3; Shot 'start-sau-khi-thoat'; [W]::Core(0)
$e=$e0; $t=$t0
if($s0 -le 0 -or $e -ne 0 -or $t -le $x0 -or -not $dead -or -not $menuOk -or $rg -ne "$($s0-8)-$($x0+189+8)" -or $rg1 -ne 'none'){ throw "FAIL: chay s=$s0 t=$x0, thoat s=$e t=$t" }
"PASS"
