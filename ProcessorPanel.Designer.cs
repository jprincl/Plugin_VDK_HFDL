namespace SDRSharp.HFDL
{
    partial class ProcessorPanel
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
            enableCheckBox = new System.Windows.Forms.CheckBox();
            statusLabel = new System.Windows.Forms.Label();
            messagesCheckBox = new System.Windows.Forms.CheckBox();
            togglesTableLayoutPanel = new SDRSharp.PanView.DoubleBufferedTableLayoutPanel();
            mainTableLayoutPanel = new SDRSharp.PanView.DoubleBufferedTableLayoutPanel();
            refreshTimer = new System.Windows.Forms.Timer(components);
            toolTip = new System.Windows.Forms.ToolTip(components);
            togglesTableLayoutPanel.SuspendLayout();
            mainTableLayoutPanel.SuspendLayout();
            SuspendLayout();
            //
            // enableCheckBox
            //
            enableCheckBox.Anchor = System.Windows.Forms.AnchorStyles.Left;
            enableCheckBox.AutoSize = true;
            enableCheckBox.Margin = new System.Windows.Forms.Padding(3);
            enableCheckBox.Name = "enableCheckBox";
            enableCheckBox.TabIndex = 0;
            enableCheckBox.Text = "Enabled";
            enableCheckBox.CheckedChanged += enableCheckBox_ValueChanged;
            //
            // statusLabel
            //
            statusLabel.Anchor = System.Windows.Forms.AnchorStyles.Right;
            statusLabel.AutoSize = true;
            statusLabel.Margin = new System.Windows.Forms.Padding(3);
            statusLabel.Name = "statusLabel";
            statusLabel.TabIndex = 1;
            statusLabel.Text = "Off";
            statusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            //
            // messagesCheckBox
            //
            messagesCheckBox.Appearance = System.Windows.Forms.Appearance.Button;
            messagesCheckBox.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Center;
            messagesCheckBox.FlatAppearance.BorderSize = 0;
            messagesCheckBox.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            messagesCheckBox.Margin = new System.Windows.Forms.Padding(3);
            messagesCheckBox.Name = "messagesCheckBox";
            messagesCheckBox.Size = new System.Drawing.Size(40, 40);
            messagesCheckBox.TabIndex = 0;
            messagesCheckBox.Text = "";
            messagesCheckBox.CheckedChanged += messagesCheckBox_CheckedChanged;
            //
            // togglesTableLayoutPanel
            //
            togglesTableLayoutPanel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            togglesTableLayoutPanel.AutoSize = true;
            togglesTableLayoutPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            togglesTableLayoutPanel.ColumnCount = 1;
            togglesTableLayoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            togglesTableLayoutPanel.Controls.Add(messagesCheckBox, 0, 0);
            togglesTableLayoutPanel.Margin = new System.Windows.Forms.Padding(0);
            togglesTableLayoutPanel.Name = "togglesTableLayoutPanel";
            togglesTableLayoutPanel.RowCount = 1;
            togglesTableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            togglesTableLayoutPanel.TabIndex = 2;
            //
            // mainTableLayoutPanel
            //
            mainTableLayoutPanel.AutoSize = true;
            mainTableLayoutPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            mainTableLayoutPanel.ColumnCount = 2;
            mainTableLayoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            mainTableLayoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            mainTableLayoutPanel.Controls.Add(enableCheckBox, 0, 0);
            mainTableLayoutPanel.Controls.Add(statusLabel, 1, 0);
            mainTableLayoutPanel.Controls.Add(togglesTableLayoutPanel, 0, 1);
            mainTableLayoutPanel.SetColumnSpan(togglesTableLayoutPanel, 2);
            mainTableLayoutPanel.Dock = System.Windows.Forms.DockStyle.Top;
            mainTableLayoutPanel.Location = new System.Drawing.Point(0, 0);
            mainTableLayoutPanel.Name = "mainTableLayoutPanel";
            mainTableLayoutPanel.RowCount = 2;
            mainTableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            mainTableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            mainTableLayoutPanel.Size = new System.Drawing.Size(240, 72);
            mainTableLayoutPanel.TabIndex = 0;
            //
            // refreshTimer
            //
            refreshTimer.Interval = 500;
            refreshTimer.Tick += refreshTimer_Tick;
            //
            // ProcessorPanel
            //
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            Controls.Add(mainTableLayoutPanel);
            Name = "ProcessorPanel";
            Size = new System.Drawing.Size(240, 72);
            togglesTableLayoutPanel.ResumeLayout(false);
            mainTableLayoutPanel.ResumeLayout(false);
            mainTableLayoutPanel.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private System.Windows.Forms.CheckBox enableCheckBox;
        private System.Windows.Forms.Label statusLabel;
        private System.Windows.Forms.CheckBox messagesCheckBox;
        private SDRSharp.PanView.DoubleBufferedTableLayoutPanel togglesTableLayoutPanel;
        private SDRSharp.PanView.DoubleBufferedTableLayoutPanel mainTableLayoutPanel;
        private System.Windows.Forms.Timer refreshTimer;
        private System.Windows.Forms.ToolTip toolTip;
    }
}
