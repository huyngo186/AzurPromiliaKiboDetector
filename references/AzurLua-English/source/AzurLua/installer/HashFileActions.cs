using System;
using System.IO;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

public static class AzurLuaHashFiles {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFile(string path,uint access,uint sharing,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetFileInformationByHandle(SafeFileHandle file,int kind,IntPtr value,uint length);
    static FileStream Open(string path,bool create){
        var handle=CreateFile(path,create?0xC0010000u:0x80010000u,1,IntPtr.Zero,create?1u:3u,0x00200080,IntPtr.Zero);
        if(handle.IsInvalid){int error=Marshal.GetLastWin32Error();handle.Dispose();throw new Win32Exception(error);}
        return new FileStream(handle,create?FileAccess.ReadWrite:FileAccess.Read);
    }
    static string Hash(Stream file){file.Position=0;using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();}
    static void Delete(FileStream file){
        IntPtr data=Marshal.AllocHGlobal(4);
        try{Marshal.WriteInt32(data,1);if(!SetFileInformationByHandle(file.SafeFileHandle,4,data,4))throw new Win32Exception(Marshal.GetLastWin32Error());}finally{Marshal.FreeHGlobal(data);}
    }
    static void Rename(FileStream file,string path){
        byte[] name=Encoding.Unicode.GetBytes(Path.GetFullPath(path)+"\0");int offset=IntPtr.Size==8?20:12;IntPtr data=Marshal.AllocHGlobal(offset+name.Length);
        try{
            for(int i=0;i<offset;i++)Marshal.WriteByte(data,i,0);
            Marshal.WriteInt32(data,offset-4,name.Length-2);Marshal.Copy(name,0,IntPtr.Add(data,offset),name.Length);
            if(!SetFileInformationByHandle(file.SafeFileHandle,3,data,(uint)(offset+name.Length)))throw new Win32Exception(Marshal.GetLastWin32Error());
        }finally{Marshal.FreeHGlobal(data);}
    }
    public static string Apply(string path,string expected,string backup,string backupExpected){
        if(Directory.Exists(path))return "directory_preserved";
        FileStream staged=null;bool renamed=false;
        try{
            if(!String.IsNullOrEmpty(backup)){
                using(var original=new FileStream(backup,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    if(!String.Equals(Hash(original),backupExpected,StringComparison.OrdinalIgnoreCase))return "backup_hash_mismatch";
                    staged=Open(path+".azurlua-restore-"+Guid.NewGuid().ToString("N"),true);
                    original.Position=0;original.CopyTo(staged);staged.Flush(true);
                    if(!String.Equals(Hash(staged),backupExpected,StringComparison.OrdinalIgnoreCase))throw new IOException("Staged backup hash mismatch.");
                }
            }
            if(File.Exists(path)){
                // Deny writes and renames while hashing. Delete this same handle,
                // so a different file cannot be substituted between check and deletion.
                using(var current=Open(path,false)){
                    string actual=Hash(current);
                    if(backup!=null&&String.Equals(actual,backupExpected,StringComparison.OrdinalIgnoreCase))return "already_restored";
                    if(!String.Equals(actual,expected,StringComparison.OrdinalIgnoreCase))return "modified_preserved";
                    Delete(current);
                }
            }else if(staged==null)return "already_missing";
            if(staged!=null){Rename(staged,path);renamed=true;return "restored";}
            return "removed";
        }finally{
            if(staged!=null){try{if(!renamed)Delete(staged);}finally{staged.Dispose();}}
        }
    }
}
