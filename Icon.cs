using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
class IconBuilder {
    static void Main(){
        using(var file=new BinaryWriter(File.Create(@"out\snow.ico"))){
            file.Write((short)0);file.Write((short)1);
            int[] sizes={16,24,32,48,64,128,256};
            file.Write((short)sizes.Length);
            int index=6,offset=6+sizes.Length*16;
            foreach(int n in sizes){
                using(var bitmap=new Bitmap(n,n))
                using(var g=Graphics.FromImage(bitmap))
                using(var image=new MemoryStream()){
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.ScaleTransform(n/128f,n/128f);
                    using(var brush=new LinearGradientBrush(new Rectangle(0,0,128,128),Color.FromArgb(25,57,105),Color.FromArgb(7,134,144),65))
                        g.FillEllipse(brush,2,2,124,124);
                    g.TranslateTransform(64,64);
                    using(var pen=new Pen(Color.White,7)){
                        pen.StartCap=pen.EndCap=LineCap.Round;
                        for(int i=0;i<6;i++){
                            g.DrawLine(pen,0,0,0,-46);
                            g.DrawLines(pen,new Point[]{new Point(-12,-38),new Point(0,-26),new Point(12,-38)});
                            g.RotateTransform(60);
                        }
                    }
                    g.FillEllipse(Brushes.Gold,-10,-10,20,20);
                    bitmap.Save(image,ImageFormat.Png);
                    file.BaseStream.Position=index;
                    file.Write((byte)n);file.Write((byte)n);file.Write((short)0);
                    file.Write((short)1);file.Write((short)32);file.Write((int)image.Length);file.Write(offset);
                    file.BaseStream.Position=offset;file.Write(image.ToArray());index+=16;offset+=(int)image.Length;
                }
            }
        }
    }
}
