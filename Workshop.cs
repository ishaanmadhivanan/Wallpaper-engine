using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using Microsoft.Win32;

[DataContract]
class Workshop {
 [DataMember] public string title;
 [DataMember] public string type {get;set;}
 [DataMember] public string file;
 public static readonly string[] extensions={".mp4",".webm",".wmv",".m4v",".avi",".mov",".mkv",".gif",".jpeg",".jpg",".png",".bmp",".tif",".tiff"};
 public static Workshop Read(string json){
 if(!File.Exists(json)||new FileInfo(json).Length>4194304)throw new IOException("Choose a downloaded project.json or its video file.");
 Workshop p;
 using(var stream=File.OpenRead(json))p=(Workshop)new DataContractJsonSerializer(typeof(Workshop)).ReadObject(stream);
 if(p==null||!String.Equals(p.type,"video",StringComparison.OrdinalIgnoreCase))
 throw new IOException("Drift imports Video projects only. Scene, Web and Application projects need Wallpaper Engine.");
 if(String.IsNullOrWhiteSpace(p.file)||Path.IsPathRooted(p.file)||p.file.Contains(":")||!extensions.Contains(Path.GetExtension(p.file).ToLowerInvariant()))
 throw new IOException("This project does not reference a supported local video.");
 string root=Path.GetFullPath(Path.GetDirectoryName(json))+Path.DirectorySeparatorChar;
 string path=Path.GetFullPath(Path.Combine(root,p.file));
 if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!File.Exists(path))throw new IOException("The project video is missing from its folder.");
 p.file=path;if(String.IsNullOrWhiteSpace(p.title))p.title=Path.GetFileNameWithoutExtension(path);
 return p;
 }
 public static IEnumerable<string> Roots(){
 var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 string steam=null;try{steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;}catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
 if(String.IsNullOrWhiteSpace(steam))steam=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
 paths.Add(steam);
 string vdf=Path.Combine(steam,"steamapps","libraryfolders.vdf");
 if(File.Exists(vdf))foreach(var line in File.ReadLines(vdf)){
 var fields=line.Split('"');
 if(fields.Length>=4&&fields[1]=="path"&&fields[3].Length>=3&&fields[3][1]==':')paths.Add(fields[3].Replace(@"\\",@"\"));
 }
 return paths.Select(s=>Path.Combine(s,"steamapps","workshop","content","431960")).Where(Directory.Exists);
 }
}


