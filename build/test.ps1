param($Exe)
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Windows.Forms,System.Drawing
Add-Type @"
using System;using System.Runtime.InteropServices;public class K{[DllImport("user32.dll")]public static extern void keybd_event(byte k,byte s,uint f,UIntPtr e);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindowEx(IntPtr p,IntPtr a,string c,string n);
[DllImport("user32.dll")]public static extern int GetWindowRgnBox(IntPtr h,out R r);[StructLayout(LayoutKind.Sequential)]public struct R{public int a,b,c,d;}
public static void Win(){keybd_event(0x5B,0,0,UIntPtr.Zero);keybd_event(0x5B,0,2,UIntPtr.Zero);}}
"@
New-Item -ItemType Directory -Force dist\test | Out-Null
"== goc"
$W=[Windows.Automation.TreeWalker]::RawViewWalker
function Tree($e,$d){ if($d -gt 5 -or $script:c -gt 60){return}; $script:c++; $i=$e.Current; "ui $('  '*$d)$($i.ClassName) | $($i.AutomationId) | $($i.Name) | $($i.BoundingRectangle)"
  $k=$W.GetFirstChild($e); $n=0; while($k -and $n -lt 8){ Tree $k ($d+1); $k=$W.GetNextSibling($k); $n++ } }
$h=[K]::FindWindowEx(0,0,'Windows.UI.Core.CoreWindow','Start'); "ui hwnd $h"
$sw=[Diagnostics.Stopwatch]::StartNew(); $script:c=0; Tree ([Windows.Automation.AutomationElement]::FromHandle($h)) 0; "ui dang dong: $($sw.ElapsedMilliseconds)ms"
[K]::Win(); Start-Sleep 3
$h=[K]::FindWindowEx(0,0,'Windows.UI.Core.CoreWindow','Start')
$r=New-Object K+R; "ui rgn $([K]::GetWindowRgnBox($h,[ref]$r)) $($r.a) $($r.b) $($r.c) $($r.d)"
$sw.Restart(); $script:c=0; Tree ([Windows.Automation.AutomationElement]::FromHandle($h)) 0; "ui dang mo: $($sw.ElapsedMilliseconds)ms"
"ui reg:"; Get-ChildItem HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartPage -ErrorAction SilentlyContinue | Out-String
"PASS"
Set-Content dist\test\1-x.txt x
