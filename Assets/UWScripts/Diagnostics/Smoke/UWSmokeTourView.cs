using System;
using UnityEngine;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// WHAT THE TOUR SEES IN A PICTURE OF THE SCREEN: whether the middle of the view, where no window stands, shows the world. A
    /// view of one colour alone is no world, and the engine's pink stands where a material lost its shader.
    /// </summary>
    internal sealed class UWSmokeTourView
    {
        /// <summary>Every so many points across and down one is looked at.</summary>
        private const int Step = 4;

        /// <summary>The standard deviation of the brightness (0 to 255) under which a view is one colour.</summary>
        private const double FlatSpread = 0.6;

        /// <summary>The share of pink points a view of the game never has.</summary>
        private const double PinkShare = 0.002;

        private UWSmokeTourView(double brightness, double spread, double pink)
        {
            Brightness = brightness;
            Spread = spread;
            Pink = pink;
        }

        /// <summary>The mean brightness, 0 to 255.</summary>
        public double Brightness { get; }

        /// <summary>How far the brightness spreads about its mean: how much there is to see.</summary>
        public double Spread { get; }

        private double Pink { get; }

        /// <summary>What is wrong with the view, null for nothing.</summary>
        public string Fault => Pink > PinkShare ? "the pink of a missing shader on " + (Pink * 100).ToString("0.0") + " % of the view"
            : Spread < FlatSpread ? "one colour alone (brightness " + Brightness.ToString("0.0") + ")"
            : null;

        /// <summary>The middle of the picture: half its width and height, above the windows at the bottom.</summary>
        public static UWSmokeTourView Of(Texture2D picture)
        {
            Color32[] points = picture.GetPixels32();
            int count = 0;
            int pink = 0;
            double sum = 0;
            double squares = 0;

            for (int y = picture.height * 3 / 10; y < picture.height * 8 / 10; y += Step)
            {
                for (int x = picture.width / 4; x < picture.width * 3 / 4; x += Step)
                {
                    Color32 point = points[(y * picture.width) + x];
                    double bright = (0.299 * point.r) + (0.587 * point.g) + (0.114 * point.b);

                    count++;
                    sum += bright;
                    squares += bright * bright;

                    if (point.r > 235 && point.b > 235 && point.g < 25)
                        pink++;
                }
            }

            double mean = sum / count;

            return new UWSmokeTourView(mean, Math.Sqrt(Math.Max(0, (squares / count) - (mean * mean))), (double)pink / count);
        }
    }
}
