namespace SDRSharp.HFDL
{
    partial class MessagesPanel
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            framesCaptionLabel = new System.Windows.Forms.Label();
            framesLabel = new System.Windows.Forms.Label();
            noiseCaptionLabel = new System.Windows.Forms.Label();
            noiseLabel = new System.Windows.Forms.Label();
            messageTextBox = new SDRSharp.HFDL.MessageTextBox();
            clearButton = new System.Windows.Forms.Button();
            mainTableLayoutPanel = new SDRSharp.PanView.DoubleBufferedTableLayoutPanel();
            refreshTimer = new System.Windows.Forms.Timer(components);
            toolTip = new System.Windows.Forms.ToolTip(components);
            mainTableLayoutPanel.SuspendLayout();
            SuspendLayout();
            //
            // framesCaptionLabel
            //
            framesCaptionLabel.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            framesCaptionLabel.AutoSize = true;
            framesCaptionLabel.Margin = new System.Windows.Forms.Padding(3);
            framesCaptionLabel.Name = "framesCaptionLabel";
            framesCaptionLabel.TabIndex = 0;
            framesCaptionLabel.Text = "Frames";
            framesCaptionLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // framesLabel
            //
            framesLabel.Anchor = System.Windows.Forms.AnchorStyles.Right;
            framesLabel.AutoSize = true;
            framesLabel.Margin = new System.Windows.Forms.Padding(3);
            framesLabel.Name = "framesLabel";
            framesLabel.TabIndex = 1;
            framesLabel.Text = "-";
            framesLabel.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            //
            // noiseCaptionLabel
            //
            noiseCaptionLabel.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            noiseCaptionLabel.AutoSize = true;
            noiseCaptionLabel.Margin = new System.Windows.Forms.Padding(3);
            noiseCaptionLabel.Name = "noiseCaptionLabel";
            noiseCaptionLabel.TabIndex = 2;
            noiseCaptionLabel.Text = "Noise (dB re IQ 1.0)";
            noiseCaptionLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // noiseLabel
            //
            noiseLabel.Anchor = System.Windows.Forms.AnchorStyles.Right;
            noiseLabel.AutoSize = true;
            noiseLabel.Margin = new System.Windows.Forms.Padding(3);
            noiseLabel.Name = "noiseLabel";
            noiseLabel.TabIndex = 3;
            noiseLabel.Text = "-";
            noiseLabel.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            //
            // messageTextBox
            //
            messageTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            messageTextBox.Font = new System.Drawing.Font("Consolas", 10F);
            messageTextBox.Margin = new System.Windows.Forms.Padding(3);
            messageTextBox.Name = "messageTextBox";
            messageTextBox.Size = new System.Drawing.Size(594, 160);
            messageTextBox.TabIndex = 4;
            mainTableLayoutPanel.SetColumnSpan(messageTextBox, 2);
            //
            // clearButton
            //
            clearButton.Anchor = System.Windows.Forms.AnchorStyles.Left;
            clearButton.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Center;
            clearButton.FlatAppearance.BorderSize = 0;
            clearButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            clearButton.Margin = new System.Windows.Forms.Padding(3);
            clearButton.Name = "clearButton";
            clearButton.Size = new System.Drawing.Size(40, 40);
            clearButton.TabIndex = 5;
            clearButton.Text = "";
            clearButton.Click += clearButton_Click;
            //
            // mainTableLayoutPanel
            //
            mainTableLayoutPanel.ColumnCount = 2;
            mainTableLayoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            mainTableLayoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            mainTableLayoutPanel.Controls.Add(framesCaptionLabel, 0, 0);
            mainTableLayoutPanel.Controls.Add(framesLabel, 1, 0);
            mainTableLayoutPanel.Controls.Add(noiseCaptionLabel, 0, 1);
            mainTableLayoutPanel.Controls.Add(noiseLabel, 1, 1);
            mainTableLayoutPanel.Controls.Add(messageTextBox, 0, 2);
            mainTableLayoutPanel.Controls.Add(clearButton, 0, 3);
            mainTableLayoutPanel.Dock = System.Windows.Forms.DockStyle.Fill;
            mainTableLayoutPanel.Location = new System.Drawing.Point(0, 0);
            mainTableLayoutPanel.Margin = new System.Windows.Forms.Padding(0);
            mainTableLayoutPanel.Name = "mainTableLayoutPanel";
            mainTableLayoutPanel.RowCount = 4;
            mainTableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            mainTableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            mainTableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            mainTableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            mainTableLayoutPanel.Size = new System.Drawing.Size(600, 260);
            mainTableLayoutPanel.TabIndex = 0;
            //
            // refreshTimer
            //
            refreshTimer.Interval = 500;
            refreshTimer.Tick += refreshTimer_Tick;
            //
            // MessagesPanel
            //
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            Controls.Add(mainTableLayoutPanel);
            Name = "MessagesPanel";
            Size = new System.Drawing.Size(600, 260);
            mainTableLayoutPanel.ResumeLayout(false);
            mainTableLayoutPanel.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Label framesCaptionLabel;
        private System.Windows.Forms.Label framesLabel;
        private System.Windows.Forms.Label noiseCaptionLabel;
        private System.Windows.Forms.Label noiseLabel;
        private SDRSharp.HFDL.MessageTextBox messageTextBox;
        private System.Windows.Forms.Button clearButton;
        private SDRSharp.PanView.DoubleBufferedTableLayoutPanel mainTableLayoutPanel;
        private System.Windows.Forms.Timer refreshTimer;
        private System.Windows.Forms.ToolTip toolTip;
    }
}
