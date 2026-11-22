using System;
using System.Drawing;
using System.Windows.Forms;

namespace WaifuTron.HOME
{
   
    public class HomeForm : Form
    {
        private readonly Label titleLabel;
        private readonly Button startButton;
        private readonly Button exitButton;

        public HomeForm()
        {
         
            Text = "WaifuTron - Home";
            ClientSize = new Size(1280, 720);      
            MinimumSize = new Size(960, 540);      
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(30, 30, 40);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(40)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            Controls.Add(layout);

       
            titleLabel = new Label
            {
                Text = "WaifuTron",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 48, FontStyle.Bold),
                ForeColor = Color.White
            };
            layout.Controls.Add(titleLabel, 0, 0);

            startButton = CreateButton("Start");
            startButton.Click += StartButton_Click;
            layout.Controls.Add(startButton, 0, 1);

            exitButton = CreateButton("Exit");
            exitButton.Click += (s, e) => Close();
            layout.Controls.Add(exitButton, 0, 2);
        }

        private static Button CreateButton(string text)
        {
            return new Button
            {
                Text = text,
                Size = new Size(280, 60),
                Anchor = AnchorStyles.None,   
                Font = new Font("Segoe UI", 16),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(90, 80, 200),
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
        }

        private void StartButton_Click(object sender, EventArgs e)
        {
            
            MessageBox.Show("Start clicked!");
        }
    }
}