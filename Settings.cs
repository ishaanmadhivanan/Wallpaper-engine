using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Turns a scene's own properties into options with readable names, and adds the ones Drift provides.
static class Settings{
 // key, group, label. Properties that are only headings or credits are left out.
 static readonly string[] warbler={
 "newproperty36|Scene|Background","newproperty37|Scene|Tint the background","newproperty4|Scene|Your own background","newproperty24|Scene|Cherry petals","newproperty6|Scene|Smoke","newproperty8|Scene|Katana flames","newproperty21|Scene|Eye flame","newproperty9|Scene|Mouse petals",
 "newproperty|Clock|Bottom right","newproperty3|Clock|Top left","newproperty2|Clock|Color","rgb|Clock|Cycle colors","rgb1|Clock|Cycle speed",
 "newproperty11|Music|Bars behind her","newproperty23|Music|Upper color","newproperty22|Music|Lower color","newproperty7|Music|Bars on the katana","newproperty10|Music|Bars across her","newproperty12|Music|Bars at the bottom",
 "newproperty13|Bottom bars|Number of bars","newproperty14|Bottom bars|Gap","newproperty15|Bottom bars|Front fill","newproperty17|Bottom bars|Back fill","newproperty16|Bottom bars|Front outline","newproperty18|Bottom bars|Back outline","newproperty20|Bottom bars|Front color","newproperty19|Bottom bars|Back color",
 "newproperty29|Text|Show text","newproperty27|Text|Words","newproperty26|Text|Color","newproperty25|Text|Size","newproperty28|Text|Depth"};
 static readonly string[] backgrounds={"Night (original)","Purple","Pink","Blue","Cyan"};
 static string Plain(object v){return Regex.Replace(Regex.Replace(Convert.ToString(v,CultureInfo.InvariantCulture)??"","<[^>]*>|&nbsp;"," "),"\\s+"," ").Trim();}
 static Option Own(string key,string group,string label,string type,string value,double max=1){return new Option{key=key,group=group,label=label,type=type,value=value,max=max};}
 public static void Fill(Look look,Map properties,Package scene){
 properties=properties??new Map();var found=new List<Option>();
 foreach(var pair in properties.OrderBy(p=>Look.Num(Package.Get(p.Value,"order")))){
 string type=Package.Get(pair.Value,"type") as string;if(!new[]{"bool","combo","color","slider","textinput","scenetexture"}.Contains(type)||pair.Key=="schemecolor")continue;
 var o=new Option{key=pair.Key,type=type,group="Wallpaper",label=Plain(Package.Get(pair.Value,"text")),value=Convert.ToString(Package.Get(pair.Value,"value"),CultureInfo.InvariantCulture)??"",min=Look.Num(Package.Get(pair.Value,"min"),0),max=Look.Num(Package.Get(pair.Value,"max"),1)};
 foreach(var c in Package.Get(pair.Value,"options") as object[]??new object[0])o.choices.Add(new KeyValuePair<string,string>(Convert.ToString(Package.Get(c,"value"),CultureInfo.InvariantCulture),Plain(Package.Get(c,"label"))));
 if(type=="bool")o.value=o.value.ToLowerInvariant();if(o.label.Length==0||o.label.StartsWith("ui_"))o.label=pair.Key;found.Add(o);
 }
 if(scene.sakura){
 var named=new List<Option>();
 foreach(string line in warbler){
 var bits=line.Split('|');var o=found.FirstOrDefault(f=>f.key==bits[0]);if(o==null)continue;o.group=bits[1];o.label=bits[2];
 if(o.key=="newproperty36")for(int i=0;i<o.choices.Count&&i<backgrounds.Length;i++)o.choices[i]=new KeyValuePair<string,string>(o.choices[i].Key,backgrounds[i]);
 if(o.key=="newproperty"||o.key=="newproperty3")for(int i=0;i<o.choices.Count;i++)o.choices[i]=new KeyValuePair<string,string>(o.choices[i].Key,i==0?"Off":Words.styles[Math.Min(i-1,Words.styles.Length-1)]);
 named.Add(o);
 }
 named.Insert(0,Own("drift.dragonAttack","Scene","Dragon attack loop","bool","false"));
 found=named;
 }
 bool clock=scene.nodes.Any(n=>n.text&&n.words.script),music=scene.nodes.Any(n=>n.effects.Any(e=>Scene.IsBars(e)||e.Combo("AUDIOPROCESSING",0)>0));
 Action<string,Option> put=(group,o)=>{int i=found.FindLastIndex(f=>f.group==group);if(i<0)found.Add(o);else found.Insert(i+1,o);};
 if(scene.nodes.Any(n=>n.effects.Any(e=>Shaders.Known(e.kind))))put("Scene",Own("drift.motion","Scene","Flowing motion","bool","true"));
 if(scene.parallax)put("Scene",Own("drift.depth","Scene","Mouse depth","slider","1",2));
 if(clock){put("Clock",Own("drift.clock12","Clock","12-hour clock","bool","false"));put("Clock",Own("drift.seconds","Clock","Show seconds","bool","false"));}
 if(music){put("Music",Own("drift.music","Music","React to PC sound","bool","true"));put("Music",Own("drift.gain","Music","Sensitivity","slider","1",3));}
 foreach(var o in found)look.Add(o);
 }
}
