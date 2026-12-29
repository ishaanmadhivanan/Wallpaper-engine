using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

// One setting that a wallpaper offers.
sealed class Option{
 public string key,label,group,type,value;public double min,max=1;
 public List<KeyValuePair<string,string>> choices=new List<KeyValuePair<string,string>>();
}
// The settings of one wallpaper: the file's own defaults plus what the user changed. Changes are saved per wallpaper.
sealed class Look{
 public readonly List<Option> options=new List<Option>();
 readonly string file;readonly Dictionary<string,string> defaults=new Dictionary<string,string>();
 volatile Dictionary<string,string> changed=new Dictionary<string,string>();
 int version=1;public int Version{get{return Thread.VolatileRead(ref version);}}
 public Look(string save){file=save;}
 public void Add(Option o){options.Add(o);defaults[o.key]=o.value;}
 public bool Has(string key){return defaults.ContainsKey(key)||changed.ContainsKey(key);}
 public string this[string key]{get{string v;return changed.TryGetValue(key,out v)||defaults.TryGetValue(key,out v)?v:"";}}
 public bool On(string key){return String.Equals(this[key],"true",StringComparison.OrdinalIgnoreCase);}
 public double Number(string key,double other=0){return Num(this[key],other);}
 public double[] Numbers(string key){return List(this[key]);}
 // The render threads read this while the window writes, so every change swaps in a new table.
 public void Set(string key,string value){
 if(this[key]==value)return;
 var next=new Dictionary<string,string>(changed);string normal;
 if(defaults.TryGetValue(key,out normal)&&normal==value)next.Remove(key);else next[key]=value;
 changed=next;Interlocked.Increment(ref version);
 }
 public void Reset(){changed=new Dictionary<string,string>();Interlocked.Increment(ref version);}
 public bool Edited{get{return changed.Count>0;}}
 public void Load(){
 try{
 if(!File.Exists(file)||new FileInfo(file).Length>1048576)return;
 var saved=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(file,Encoding.UTF8)) as Map;if(saved==null)return;
 changed=saved.Where(p=>p.Value is string).ToDictionary(p=>p.Key,p=>(string)p.Value);Interlocked.Increment(ref version);
 }catch(Exception){}
 }
 public void Save(){Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,new JavaScriptSerializer().Serialize(changed),Encoding.UTF8);}
 public static double Num(object v,double other=0){double d;return double.TryParse(Convert.ToString(v,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out d)&&Math.Abs(d)<10000000?d:other;}
 public static double[] List(string text){return (text??"").Split(new[]{' ',','},StringSplitOptions.RemoveEmptyEntries).Select(s=>Num(s)).ToArray();}
 public static string Text(double v){return v.ToString("0.####",CultureInfo.InvariantCulture);}
}
