using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using F=System.Windows.Forms;

// Builds the settings list for a scene. Every change applies at once.
static class Customize{
 static readonly HashSet<string> open=new HashSet<string>{"Scene","Wallpaper"};
 static Brush Paint(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
 static TextBlock Label(string text){return new TextBlock{Text=text,Foreground=Paint("#D3D7E0"),FontSize=13,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,4)};}
 static Color Tint(double[] c){Func<int,byte> b=i=>(byte)Math.Round(255*Math.Max(0,Math.Min(1,i<c.Length?c[i]:0)));return Color.FromRgb(b(0),b(1),b(2));}
 public static void Fill(StackPanel panel,Look look,Action changed,Action<string> say){
 panel.Children.Clear();
 foreach(var set in look.options.GroupBy(o=>o.group)){
 string group=set.Key;var body=new StackPanel{Margin=new Thickness(0,4,0,10),Visibility=open.Contains(group)?Visibility.Visible:Visibility.Collapsed};
 var head=new Button{Padding=new Thickness(10,7,10,7),Margin=new Thickness(0,0,0,4),FontSize=13};Action name=delegate{head.Content=new TextBlock{Text=(body.Visibility==Visibility.Visible?"▾   ":"▸   ")+group,FontWeight=FontWeights.SemiBold,Width=170};};name();
 head.Click+=delegate{bool show=body.Visibility!=Visibility.Visible;body.Visibility=show?Visibility.Visible:Visibility.Collapsed;if(show)open.Add(group);else open.Remove(group);name();};
 panel.Children.Add(head);panel.Children.Add(body);
 foreach(var option in set)Row(body,look,option,changed,say);
 if(group=="Clock"||group=="Text")body.Children.Add(new TextBlock{Text="Drag it in the preview to move it.",Foreground=Paint("#A8B1C3"),FontSize=12,TextWrapping=TextWrapping.Wrap});
 }}
 static void Row(StackPanel body,Look look,Option o,Action changed,Action<string> say){
 Action<string> set=v=>{look.Set(o.key,v);changed();};
 if(o.type=="bool"){
 var box=new CheckBox{Content=o.label,IsChecked=look.On(o.key),Margin=new Thickness(0,3,0,7)};box.Click+=delegate{set(box.IsChecked==true?"true":"false");};body.Children.Add(box);return;
 }
 var row=new StackPanel{Margin=new Thickness(0,2,0,10)};body.Children.Add(row);
 if(o.type=="combo"){
 row.Children.Add(Label(o.label));var box=new ComboBox{Padding=new Thickness(8,4,8,4),FontSize=13};foreach(var c in o.choices)box.Items.Add(c.Value);
 box.SelectedIndex=Math.Max(0,o.choices.FindIndex(c=>c.Key==look[o.key]));box.SelectionChanged+=delegate{if(box.SelectedIndex>=0)set(o.choices[box.SelectedIndex].Key);};row.Children.Add(box);
 }else if(o.type=="slider"){
 var label=Label("");bool whole=o.max-o.min>=20;Action show=delegate{label.Text=o.label+"   "+look.Number(o.key).ToString(whole?"0":"0.##");};show();
 var bar=new Slider{Minimum=o.min,Maximum=o.max,Value=look.Number(o.key),SmallChange=(o.max-o.min)/50,LargeChange=(o.max-o.min)/10,IsMoveToPointEnabled=true};if(whole){bar.TickFrequency=1;bar.IsSnapToTickEnabled=true;}
 bar.ValueChanged+=delegate{set(Look.Text(bar.Value));show();};row.Children.Add(label);row.Children.Add(bar);
 }else if(o.type=="color"){
 var chip=new Border{Width=30,Height=18,CornerRadius=new CornerRadius(4),Background=new SolidColorBrush(Tint(look.Numbers(o.key))),Margin=new Thickness(0,0,10,0)};
 var line=new StackPanel{Orientation=Orientation.Horizontal,Width=170};line.Children.Add(chip);line.Children.Add(new TextBlock{Text=o.label,FontSize=13,VerticalAlignment=VerticalAlignment.Center});
 var pick=new Button{Content=line,Padding=new Thickness(10,7,10,7)};
 pick.Click+=delegate{
 var now=Tint(look.Numbers(o.key));using(var dialog=new F.ColorDialog{FullOpen=true,Color=System.Drawing.Color.FromArgb(now.R,now.G,now.B)}){
 if(dialog.ShowDialog()!=F.DialogResult.OK)return;var c=dialog.Color;set(Look.Text(c.R/255.0)+" "+Look.Text(c.G/255.0)+" "+Look.Text(c.B/255.0));chip.Background=new SolidColorBrush(Color.FromRgb(c.R,c.G,c.B));}
 };row.Children.Add(pick);
 }else if(o.type=="textinput"){
 row.Children.Add(Label(o.label));var text=new TextBox{Text=look[o.key],MaxLength=200,Padding=new Thickness(6,4,6,4),FontSize=13};text.TextChanged+=delegate{set(text.Text);};row.Children.Add(text);
 }else if(o.type=="scenetexture"){
 row.Children.Add(Label(o.label));var name=new TextBlock{Foreground=Paint("#A8B1C3"),FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,5,0,0)};
 var clear=new Button{Content="Remove",Padding=new Thickness(10,6,10,6),Margin=new Thickness(8,0,0,0)};Action show=delegate{name.Text=look[o.key].Length==0?"Shows with the Night background.":Path.GetFileName(look[o.key]);clear.IsEnabled=look[o.key].Length>0;};
 var choose=new Button{Content="Choose picture",Padding=new Thickness(10,6,10,6)};
 choose.Click+=delegate{
 var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff"};if(dialog.ShowDialog()!=true)return;
 try{Picture.Check(dialog.FileName);}catch(Exception){say("Windows couldn't read that picture. Try a PNG or JPG.");return;}
 if(look.Has("newproperty36"))look.Set("newproperty36","0");set(dialog.FileName);show();
 };
 clear.Click+=delegate{set("");show();};var line=new StackPanel{Orientation=Orientation.Horizontal};line.Children.Add(choose);line.Children.Add(clear);row.Children.Add(line);row.Children.Add(name);show();
 }}
}
