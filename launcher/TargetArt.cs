using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class TargetArt {
    static Color C(string value){return (Color)ColorConverter.ConvertFromString("#"+value);}
    static Brush B(string value){return new SolidColorBrush(C(value));}
    static Brush G(string a,string b){return new LinearGradientBrush(C(a),C(b),65);}
    static void Star(DrawingContext d, double x,double y,double rad,int n,string color,double twist) {
        var path = new StreamGeometry();
        using (var ctx=path.Open()) {
            for(int i=0;i<2*n;i++) {
                double a=i*Math.PI/n+twist;
                double r=rad*(i%2==0?1:.5);
                var p=new Point(x+Math.Cos(a)*r,y+Math.Sin(a)*r);
                if (i==0) ctx.BeginFigure(p,true,true); else ctx.LineTo(p,true,false);
            }
        }
        d.DrawGeometry(B(color),null,path);
    }
    static void Disc(DrawingContext d,double x,double y,double r,double angle) {
        d.PushTransform(new TranslateTransform(x,y));
        d.PushTransform(new RotateTransform(angle));
        d.PushTransform(new ScaleTransform(r/100,r/100));
        for(int i=22;i>=0;i--)
            d.DrawEllipse(G("5228B7","170D4B"),new Pen(B("32146F"),2),new Point(-i,i*.32),83,100);
        d.DrawEllipse(G("FFF0A3","E58015"),new Pen(B("FFD868"),3),new Point(-4,1),84,101);
        d.DrawEllipse(G("FFB33C","FF3960"),new Pen(B("FFF0A1"),3),new Point(0,0),82,99);
        foreach (int i in new[]{90,72,54,34,17}) {
            bool white=i==72||i==34;
            d.DrawEllipse(white?G("FFFFFF","F8E3F8"):G("FF6550","E31457"),
                new Pen(B(white?"FFEFD7":"B8234C"),1),new Point(0,0),i*.83,i);
        }
        d.DrawEllipse(null,new Pen(B("FFEEA9"),1.8),new Point(),78,94);
        d.Pop();d.Pop();d.Pop();
    }
    internal static BitmapSource Render(bool card) {
        var v = new DrawingVisual();
        using(var d=v.RenderOpen()) {
            d.PushTransform(new ScaleTransform(2,2));
            if(card) {d.PushTransform(new TranslateTransform(-272,0));d.PushTransform(new ScaleTransform(1.34,1));}
            d.DrawRectangle(G("23377A","5F159C"),null,new Rect(0,0,660,440));
            var rnd=new Random(731);
            for(int i=0;i<40;i++) {
                double a=i*Math.PI/20;
                var center=new Point(407,201);
                var p=center+new Vector(655*Math.Cos(a),655*Math.Sin(a));
                var q=center+new Vector(655*Math.Cos(a+.04+.06*rnd.NextDouble()),655*Math.Sin(a+.04+.06*rnd.NextDouble()));
                var g=new StreamGeometry();
                using (var c=g.Open()){c.BeginFigure(center,true,true);c.LineTo(p,true,false);c.LineTo(q,true,false);}
                d.DrawGeometry(B(i%2==0?"4F27E8FF":"34546AF4"),null,g);
            }
            for(int row=0; row<43; row++)for(int col=0;col<58;col++){
                double dy=(row-18)*10,dx=(col-41)*10;
                double z=Math.Min(3,Math.Max(0,(Math.Sqrt(dx*dx+dy*dy)-90)/55));
                if(z>.2)d.DrawEllipse(B("40251068"),null,new Point(col*10+(row%2)*5,row*10),z,z);
            }
            for(int i=0;i<65;i++) {
                double x=rnd.Next(237,585),y=rnd.Next(9,405);
                d.PushTransform(new RotateTransform(rnd.Next(0,145),x,y));
                d.DrawRoundedRectangle(B(new[]{"72FFE1","FFA240","FF478F","FFEC80","F4EEFF"}[i%5]),
                    null,new Rect(x,y,rnd.Next(3,8),rnd.Next(7,18)),2,2);
                d.Pop();
            }
            Disc(d,420,187,115,-22);
            Disc(d,322,315,51,28);
            Disc(d,536,353,64,-26);
            Star(d,319,87,27,5,"FFCB3E",-.3);
            Star(d,490,304,16,5,"FFF67C",.1);
            Star(d,460,44,13,4,"FFFFFF",.15);
            Star(d,348,118,20,4,"FFFFFF",.16);
            Star(d,435,340,19,4,"71FFE7",.19);
            d.DrawRectangle(new LinearGradientBrush(C("001D1532"),C("E615112D"),new Point(0,0),new Point(0,1)),null,new Rect(0,310,660,130));
            if(card){d.Pop();d.Pop();}
            d.Pop();
        }
        var image=new RenderTargetBitmap(card?1174:1076,880,96,96,PixelFormats.Pbgra32);
        image.Render(v); image.Freeze(); return image;
    }
    internal static Brush Hero() {
        string art=Environment.GetEnvironmentVariable("SVEA_ARTWORK");
        if (String.IsNullOrEmpty(art)) art=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sveakungen Arcade","Artwork","pbx");
        if (Path.IsPathRooted(art)) foreach (string name in new[]{"launcher.png","card.png"}) {
            try {
                string path=Path.Combine(art,name);
                if (!File.Exists(path) || new FileInfo(path).Length>50000000) continue;
                using(var fs=File.OpenRead(path)){
                    var pic=new BitmapImage();
                    pic.BeginInit();pic.CacheOption=BitmapCacheOption.OnLoad;pic.StreamSource=fs;
                    pic.DecodePixelWidth=1250;pic.EndInit();pic.Freeze();
                    return new ImageBrush(pic){Stretch=Stretch.UniformToFill};
                }
            }catch(Exception){}
        }
        if(Environment.GetEnvironmentVariable("SVEA_HIDE_DEFAULTS")=="1") return G("393362","16162D");
        return new ImageBrush(Render(false)){Stretch=Stretch.UniformToFill};
    }
}
