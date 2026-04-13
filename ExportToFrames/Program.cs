using System.Drawing;
using System.Drawing.Imaging;
using System.Resources;
using System.Xml.Linq;
using Xabe.FFmpeg;

namespace ExportToFrames
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            string inputPath = @"C:\Users\AMPW\Videos\【東方】Bad Apple!! ＰＶ【影絵】 - kasidid2 (360p, h264).mp4";
            string outputDir = @"C:\Users\AMPW\Documents\My Games\Kitten Space Agency\mods\KSABadAppleClouds\Frames";
            string outputDirTemp = @"C:\Users\AMPW\Documents\My Games\Kitten Space Agency\mods\KSABadAppleClouds\FramesTemp";
            string xmlPath = @"C:\Users\AMPW\Documents\My Games\Kitten Space Agency\mods\KSABadAppleClouds\Frames.xml";

            XElement assetNode = new XElement("Assets");
            File.Delete(xmlPath);
            Directory.Delete(outputDir, true);
            Directory.CreateDirectory(outputDir);
            Directory.CreateDirectory(outputDirTemp);

            Console.WriteLine("Exporting frames using ffmpeg...");
            // Extract all frames from the video using ffmpeg
            FFmpeg.SetExecutablesPath(@"D:\programms\ffmpeg\bin\");
            Func<string, string> outputFileNameBuilder = number => $"\"{Path.Combine(outputDirTemp, $"frame{number}.png")}\"";
            IMediaInfo info = await FFmpeg.GetMediaInfo(inputPath).ConfigureAwait(false);
            IVideoStream videoStream = info.VideoStreams.First()?.SetCodec(VideoCodec.png);
            IConversionResult conversionResult = await FFmpeg.Conversions.New()
                .AddStream(videoStream)
                .ExtractEveryNthFrame(1, outputFileNameBuilder)
                .AddParameter("-pix_fmt rgba", ParameterPosition.PostInput)
                .Start();
            Console.WriteLine("Exporting done, adjusting frames...");

            int frameCount = Directory.GetFiles(outputDirTemp, "*.png").Count();
            int currentFrame = 0;

            Console.Write($"\rProcessing frame {0}/{frameCount}");

            // Read all extracted frames
            foreach (string image in Directory.GetFiles(outputDirTemp, "*.png"))
            {
                currentFrame++;
                Console.Write($"\rProcessing frame {currentFrame}/{frameCount}");

                string imageName = Path.GetFileName(image);
                int frameNum = int.Parse(Path.GetFileNameWithoutExtension(image).Replace("frame_", ""));

                using (var fs = new FileStream(image, FileMode.Open, FileAccess.Read))
                using (var bmp = new Bitmap(fs))
                {
                    Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
                    BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadWrite, bmp.PixelFormat);

                    unsafe
                    {
                        byte* ptr = (byte*)data.Scan0;

                        for (int y = 0; y < bmp.Height; y++)
                        {
                            for (int x = 0; x < bmp.Width; x++)
                            {
                                int index = y * data.Stride + x * 4;

                                // BGRA format
                                ptr[index + 3] = (byte)ptr[index];
                            }
                        }
                    }

                    bmp.UnlockBits(data);

                    bmp.Save(Path.Combine(outputDir, imageName));
                    assetNode.Add(new XElement("Texture", new XAttribute("Id", $"BadAppleFrame{frameNum:D4}"), new XAttribute("Path", $"Frames/{imageName}")));
                }
            }

            Console.WriteLine("All frames finished.");

            assetNode.Save(xmlPath);
            Directory.Delete(outputDirTemp, true);
        }
    }
}
