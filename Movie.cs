using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

// Shows a video. Views of the same file share one decoder, so extra displays and the preview do not add another.
sealed class Movie:FrameworkElement,IDisposable{
 sealed class Source{public MediaPlayer player=new MediaPlayer{IsMuted=true};public List<Movie> views=new List<Movie>();public bool playing;}
 static readonly Dictionary<string,Source> open=new Dictionary<string,Source>(StringComparer.OrdinalIgnoreCase);
 readonly string file;readonly Action fail;Source source;bool active,quiet=true;Stretch fit=Stretch.UniformToFill;
 public Movie(string path,Action failed){
 file=path;fail=failed;ClipToBounds=true;
 if(!open.TryGetValue(file,out source)){
 var s=source=open[file]=new Source();
 s.player.MediaOpened+=delegate{foreach(var v in s.views)v.InvalidateVisual();};
 s.player.MediaEnded+=delegate{s.player.Position=TimeSpan.Zero;if(s.playing)s.player.Play();};
 s.player.MediaFailed+=delegate{Source now;if(open.TryGetValue(file,out now)&&now==s)open.Remove(file);foreach(var v in s.views.ToArray())v.fail();};
 s.player.Open(new Uri(file));
 }
 source.views.Add(this);
 }
 // The picture runs while any view wants it. Sound plays if any running view is unmuted.
 public void Update(bool on,bool mute,Stretch mode){
 if(source==null)return;
 active=on;quiet=mute;if(fit!=mode){fit=mode;InvalidateVisual();}Sync();
 }
 void Sync(){
 bool play=source.views.Any(v=>v.active),muted=!source.views.Any(v=>v.active&&!v.quiet);
 if(source.player.IsMuted!=muted)source.player.IsMuted=muted;
 if(play==source.playing)return;source.playing=play;
 if(play)source.player.Play();else source.player.Pause();
 }
 protected override Size MeasureOverride(Size s){return new Size();}
 protected override void OnRender(DrawingContext d){
 if(source==null)return;double w=source.player.NaturalVideoWidth,h=source.player.NaturalVideoHeight;if(w<=0||h<=0||ActualWidth<=0||ActualHeight<=0)return;
 double sx=ActualWidth/w,sy=ActualHeight/h;if(fit!=Stretch.Fill)sx=sy=fit==Stretch.Uniform?Math.Min(sx,sy):Math.Max(sx,sy);
 d.DrawVideo(source.player,new Rect((ActualWidth-w*sx)/2,(ActualHeight-h*sy)/2,w*sx,h*sy));
 }
 protected override void OnRenderSizeChanged(SizeChangedInfo i){base.OnRenderSizeChanged(i);InvalidateVisual();}
 public void Dispose(){
 if(source==null)return;
 var s=source;active=false;s.views.Remove(this);
 if(s.views.Count>0)Sync();
 else{s.playing=false;s.player.Close();Source now;if(open.TryGetValue(file,out now)&&now==s)open.Remove(file);}
 source=null;
 }
}
