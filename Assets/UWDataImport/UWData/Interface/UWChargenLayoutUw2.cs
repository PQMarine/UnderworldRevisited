#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE THE SECOND GAME'S CREATION PUTS ITS ANSWERS, as
    /// Underworld Exhumed's uw2 game/CHARGEN.C works it out: drawopt lays a question's answers out in as many
    /// columns as their height needs within 0xC4 rows (less 20 for a question), spaces the columns evenly
    /// over the right page's 0xA0 columns and centres the rows, the question one row above them; selopt
    /// finds an answer's place again, mousopt the answer under the pointer. Every y is counted up from the
    /// screen's bottom and names a top edge (UWClassicLayoutUw2.Chargen). Engine-free; the screen is
    /// UWCharacterCreationScreenUw2.
    /// </summary>
    public static class UWChargenLayoutUw2
    {
        /// <summary>A question's answers laid out: columns and rows, the space between the columns, the
        /// picture's size, the first row's top and the question's (one row higher), whether there is one.</summary>
        public struct Arrangement
        {
            public int Count;

            public int Columns;

            public int Rows;

            public int Spacing;

            public int Width;

            public int Height;

            public bool HasQuestion;

            public int QuestionY;

            public int FirstRowY;
        }

        /// <summary>drawopt: the columns, rows and spacing for count answers of a width x height
        /// picture, and where the question and the first row stand. C's division truncates towards zero:
        /// no answers (the name) still make one column and no row.</summary>
        public static Arrangement Arrange(int count, int width, int height, bool question)
        {
            int step = height + UWClassicLayoutUw2.Chargen.AnswerGap;
            int room = UWClassicLayoutUw2.Chargen.AnswerArea - (question ? UWClassicLayoutUw2.Chargen.QuestionRoom : 0);
            int columns = (((count * step) - UWClassicLayoutUw2.Chargen.AnswerGap) / room) + 1;
            int rows = (count + columns - 1) / columns;
            int hasQuestion = question ? 1 : 0;
            int y = UWClassicLayoutUw2.Chargen.AnswerTop
                - ((UWClassicLayoutUw2.Chargen.AnswerArea - ((rows + hasQuestion) * step) + UWClassicLayoutUw2.Chargen.AnswerGap) / 2);

            return new Arrangement
            {
                Count = count,
                Columns = columns,
                Rows = rows,
                Spacing = (UWClassicLayoutUw2.Chargen.RightPage - (columns * width)) / (columns + 1),
                Width = width,
                Height = height,
                HasQuestion = question,
                QuestionY = y,
                FirstRowY = question ? y - step : y
            };
        }

        /// <summary>Answer index's left edge and top (drawopt's walk, selopt's place): row by row,
        /// columns to a row, each column a picture and a space further.</summary>
        public static void Place(Arrangement arrangement, int index, out int x, out int y)
        {
            x = UWClassicLayoutUw2.Chargen.RightPage + arrangement.Spacing
                + ((index % arrangement.Columns) * (arrangement.Width + arrangement.Spacing));
            y = arrangement.FirstRowY - ((index / arrangement.Columns) * (arrangement.Height + UWClassicLayoutUw2.Chargen.AnswerGap));
        }

        /// <summary>mousopt: the answer whose picture holds the point (x, y counted up), or -1 - left of the
        /// first column, above the first row, past the last answer or in the space between.</summary>
        public static int AnswerAt(Arrangement arrangement, int x, int y)
        {
            int stepX = arrangement.Width + arrangement.Spacing;
            int stepY = arrangement.Height + UWClassicLayoutUw2.Chargen.AnswerGap;
            int left = UWClassicLayoutUw2.Chargen.RightPage + arrangement.Spacing;
            int top = arrangement.FirstRowY;

            if (y > top || x < left || stepX <= 0)
                return -1;

            int answer = ((top - y) / stepY * arrangement.Columns) + ((x - left) / stepX);

            if (answer < 0 || answer >= arrangement.Count || (x - left) / stepX >= arrangement.Columns)
                return -1;

            int inX = x - left - (stepX * (answer % arrangement.Columns));
            int inY = top - y - (stepY * (answer / arrangement.Columns));

            return inX >= arrangement.Width || inY >= arrangement.Height ? -1 : answer;
        }

        /// <summary>pickopt's keys: step moves the light by step (a row is the columns), kept inside the
        /// answers.</summary>
        public static int Move(Arrangement arrangement, int selected, int step)
        {
            int moved = selected + step;

            if (moved < 0)
                return 0;

            return moved >= arrangement.Count ? arrangement.Count - 1 : moved;
        }
    }
}
