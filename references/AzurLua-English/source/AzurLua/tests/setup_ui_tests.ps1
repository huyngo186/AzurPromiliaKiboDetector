param([Parameter(Mandatory=$true)][string]$SetupExe)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$setupPath=[IO.Path]::GetFullPath($SetupExe)
$assembly=[Reflection.Assembly]::LoadFile($setupPath)
$installer=$assembly.GetType('AzurLuaSetup.Installer')
$picker=$installer.GetMethod('CreatePicker').Invoke($null,@())
try{
    if($picker.FileName -ne 'AzurPromilia.exe' -or $picker.FilterIndex -ne 1 -or -not $picker.Filter.StartsWith('AzurPromilia.exe|AzurPromilia.exe|') -or -not $picker.Filter.EndsWith('*.exe')){throw 'Default game picker selection failed.'}
    Write-Output ('PASS picker default filename and filter: '+$picker.FileName)
    if($picker.InitialDirectory){Write-Output ('Detected default game folder: '+$picker.InitialDirectory)}
}finally{$picker.Dispose()}
Add-Type -TypeDefinition @'
using System;using System.Text;using System.Collections.Generic;using System.Runtime.InteropServices;
public static class SetupUiProbe {
 public delegate bool Callback(IntPtr h,IntPtr p);
 [DllImport("user32.dll")]public static extern bool EnumWindows(Callback c,IntPtr p);
 [DllImport("user32.dll")]public static extern bool EnumChildWindows(IntPtr h,Callback c,IntPtr p);
 [DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
 [DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
 public static IntPtr Find(int pid,string title){IntPtr found=IntPtr.Zero;EnumWindows((h,p)=>{uint owner;GetWindowThreadProcessId(h,out owner);if(owner==pid){var s=new StringBuilder(512);GetWindowText(h,s,512);if(s.ToString()==title)found=h;}return true;},IntPtr.Zero);return found;}
 public static string[] Texts(IntPtr root){var texts=new List<string>();EnumChildWindows(root,(h,p)=>{var s=new StringBuilder(512);GetWindowText(h,s,512);if(s.Length>0)texts.Add(s.ToString());return true;},IntPtr.Zero);return texts.ToArray();}
}
'@
$process=Start-Process -FilePath $setupPath -WindowStyle Hidden -PassThru
try{
    $deadline=(Get-Date).AddSeconds(8);$dialog=[IntPtr]::Zero
    do{Start-Sleep -Milliseconds 100;$dialog=[SetupUiProbe]::Find($process.Id,'AzurLua - Select AzurPromilia.exe')}while($dialog -eq [IntPtr]::Zero -and (Get-Date) -lt $deadline)
    if($dialog -eq [IntPtr]::Zero){throw 'Double click did not immediately open the game EXE picker.'}
    $form=[SetupUiProbe]::Find($process.Id,'AzurLua Setup '+[char]0x00b7+' '+$installer.GetField('Version').GetRawConstantValue())
    if($form -eq [IntPtr]::Zero){throw 'Branded installer form was not found.'}
    $labels=[SetupUiProbe]::Texts($form)
    if($labels -notcontains 'by horizon8964' -or $labels -notcontains 'AzurLua Mod Manager'){throw 'Installer branding or author missing.'}
    Write-Output 'PASS actual installer UI: branded form, horizon8964 author and immediate AzurPromilia.exe selection dialog'
    [SetupUiProbe]::PostMessage($dialog,0x10,[IntPtr]::Zero,[IntPtr]::Zero) | Out-Null
    if(-not $process.WaitForExit(3000)){throw 'Cancel did not exit setup cleanly.'}
    Write-Output 'PASS cancelling the initial picker exits without installation'
}finally{
    if(-not $process.HasExited){
        $dialog=[SetupUiProbe]::Find($process.Id,'AzurLua - Select AzurPromilia.exe')
        if($dialog -ne [IntPtr]::Zero){[SetupUiProbe]::PostMessage($dialog,0x10,[IntPtr]::Zero,[IntPtr]::Zero) | Out-Null}
        $process.CloseMainWindow() | Out-Null;$process.WaitForExit(3000) | Out-Null
    }
}
