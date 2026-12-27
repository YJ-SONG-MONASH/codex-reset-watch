using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using CodexResetWatch;

class MakeIcon {
    static void Main(string[] args) {
        WriteIcon(args[0],Color.FromArgb(70,83,211),Color.FromArgb(117,251,212));
        foreach(var band in Band.All)
            WriteIcon(Path.Combine(Path.GetDirectoryName(args[0]),band.Key+".ico"),ColorTranslator.FromHtml(band.Tray),Color.White);
    }
    static void WriteIcon(string file,Color baseColor,Color marker) {
        var sizes=new int[]{16,20,24,32,40,48,64,128};
        var entries=new List<byte[]>();
        foreach(int size in sizes) {
            using(var b=new Bitmap(size,size,PixelFormat.Format32bppArgb))
            using(var g=Graphics.FromImage(b))
            using(var pen=new Pen(Color.White,size>=24?1.85f:2.25f))
            using(var bg=new SolidBrush(baseColor))
            using(var mint=new SolidBrush(marker))
            using(var path=new GraphicsPath())
            using(var ms=new MemoryStream()) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.ScaleTransform(size/32f,size/32f);
                path.AddArc(0,0,16,16,180,90);path.AddArc(16,0,16,16,270,90);
                path.AddArc(16,16,16,16,0,90);path.AddArc(0,16,16,16,90,90);
                path.CloseFigure();g.FillPath(bg,path);
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawArc(pen,5,5,22,22,-12,294);
                if(size>=20) g.DrawArc(pen,10,10,12,12,4,261);
                g.DrawLine(pen,16,16,25,7);
                g.FillEllipse(mint,13.2f,13.2f,5.6f,5.6f);
                b.Save(ms,ImageFormat.Png);
                entries.Add(ms.ToArray());
            }
        }
        using(var f=new BinaryWriter(File.Create(file))) {
            f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++) {
                f.Write((byte)sizes[i]);f.Write((byte)sizes[i]);f.Write((short)0);
                f.Write((short)1);f.Write((short)32);f.Write(entries[i].Length);f.Write(offset);
                offset+=entries[i].Length;
            }
            foreach(var entry in entries) f.Write(entry);
        }
    }
}
