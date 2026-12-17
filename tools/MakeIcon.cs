using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
class MakeIcon {
    static void Main() {
        int[] sizes = {16,24,32,48,64,128,256};
        using(var file = new BinaryWriter(File.Create(@"build\Rest.ico"))) {
            file.Write((short)0); file.Write((short)1); file.Write((short)sizes.Length);
            int offset = 6+16*sizes.Length;
            foreach(int s in sizes) {
                using(var b = new Bitmap(s,s))
                using(var g = Graphics.FromImage(b))
                using(var fill = new SolidBrush(Color.FromArgb(12,131,108)))
                using(var leaf = new SolidBrush(Color.FromArgb(201,251,151)))
                using(var ms = new MemoryStream()) {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(s/64f,s/64f);
                    g.FillEllipse(fill,1,1,62,62);
                    var path = new GraphicsPath();
                    path.AddBezier(30,40,17,41,11,33,11,22);
                    path.AddBezier(11,22,26,21,32,28,30,40);
                    g.FillPath(leaf,path);
                    path.Reset();
                    path.AddBezier(32,50,28,28,36,16,53,14);
                    path.AddBezier(53,14,54,28,48,35,37,36);
                    path.AddLine(37,36,36,50);
                    g.FillPath(Brushes.White,path);
                    b.Save(ms,ImageFormat.Png);
                    file.Write((byte)s); file.Write((byte)s); file.Write((short)0);
                    file.Write((short)1); file.Write((short)32); file.Write((int)ms.Length); file.Write(offset);
                    var pos = file.BaseStream.Position;
                    file.BaseStream.Position=offset; file.Write(ms.ToArray()); offset+=(int)ms.Length;
                    file.BaseStream.Position=pos;
                }
            }
        }
    }
}
