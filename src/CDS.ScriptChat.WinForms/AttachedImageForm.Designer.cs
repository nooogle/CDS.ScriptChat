namespace CDS.ScriptChat.WinForms;

partial class AttachedImageForm
{
    /// <summary>
    /// Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null!;

    /// <summary>
    /// Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _disposing.Cancel();
            components?.Dispose();
        }

        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    /// Required method for Designer support - do not modify
    /// the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        _splitContainer = new System.Windows.Forms.SplitContainer();
        _imagePanel = new CDS.ImageDisplay.WinForms.BitmapDisplay.BitmapDisplayPanel();
        _noPreviewLabel = new System.Windows.Forms.Label();
        _descriptionTextBox = new System.Windows.Forms.TextBox();
        _buttonsPanel = new System.Windows.Forms.FlowLayoutPanel();
        _closeButton = new System.Windows.Forms.Button();
        _actualSizeButton = new System.Windows.Forms.Button();
        _fitButton = new System.Windows.Forms.Button();
        ((System.ComponentModel.ISupportInitialize)_splitContainer).BeginInit();
        _splitContainer.Panel1.SuspendLayout();
        _splitContainer.Panel2.SuspendLayout();
        _splitContainer.SuspendLayout();
        _buttonsPanel.SuspendLayout();
        SuspendLayout();
        //
        // _splitContainer
        //
        _splitContainer.Dock = System.Windows.Forms.DockStyle.Fill;
        _splitContainer.FixedPanel = System.Windows.Forms.FixedPanel.Panel2;
        _splitContainer.Location = new System.Drawing.Point(12, 12);
        _splitContainer.Name = "_splitContainer";
        _splitContainer.Orientation = System.Windows.Forms.Orientation.Horizontal;
        //
        // _splitContainer.Panel1
        //
        _splitContainer.Panel1.Controls.Add(_imagePanel);
        _splitContainer.Panel1.Controls.Add(_noPreviewLabel);
        _splitContainer.Panel1MinSize = 80;
        //
        // _splitContainer.Panel2
        //
        _splitContainer.Panel2.Controls.Add(_descriptionTextBox);
        _splitContainer.Panel2MinSize = 40;
        _splitContainer.Size = new System.Drawing.Size(616, 505);
        _splitContainer.SplitterDistance = 389;
        _splitContainer.SplitterWidth = 6;
        _splitContainer.TabIndex = 0;
        _splitContainer.TabStop = false;
        //
        // _imagePanel
        //
        _imagePanel.AccessibleName = "Attached image";
        _imagePanel.BackColor = System.Drawing.SystemColors.ControlDark;
        _imagePanel.Dock = System.Windows.Forms.DockStyle.Fill;
        _imagePanel.Location = new System.Drawing.Point(0, 0);
        _imagePanel.Name = "_imagePanel";
        _imagePanel.Size = new System.Drawing.Size(616, 389);
        _imagePanel.TabIndex = 0;
        _imagePanel.ZoomedOutRendering = CDS.ImageDisplay.WinForms.BitmapDisplay.ZoomedOutRendering.SmoothWhenIdle;
        _imagePanel.MouseDown += OnImagePanelMouseDown;
        _imagePanel.MouseUp += OnImagePanelMouseUp;
        _imagePanel.MouseWheel += OnImagePanelMouseWheel;
        //
        // _noPreviewLabel
        //
        _noPreviewLabel.Dock = System.Windows.Forms.DockStyle.Fill;
        _noPreviewLabel.Location = new System.Drawing.Point(0, 0);
        _noPreviewLabel.Name = "_noPreviewLabel";
        _noPreviewLabel.Size = new System.Drawing.Size(616, 389);
        _noPreviewLabel.TabIndex = 1;
        _noPreviewLabel.Text = "No preview";
        _noPreviewLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        _noPreviewLabel.Visible = false;
        //
        // _descriptionTextBox
        //
        _descriptionTextBox.AccessibleName = "What the model is told about the image";
        _descriptionTextBox.BackColor = System.Drawing.SystemColors.Window;
        _descriptionTextBox.Dock = System.Windows.Forms.DockStyle.Fill;
        _descriptionTextBox.ForeColor = System.Drawing.SystemColors.WindowText;
        _descriptionTextBox.Location = new System.Drawing.Point(0, 0);
        _descriptionTextBox.Multiline = true;
        _descriptionTextBox.Name = "_descriptionTextBox";
        _descriptionTextBox.ReadOnly = true;
        _descriptionTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
        _descriptionTextBox.Size = new System.Drawing.Size(616, 110);
        _descriptionTextBox.TabIndex = 0;
        //
        // _buttonsPanel
        //
        _buttonsPanel.AutoSize = true;
        _buttonsPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
        _buttonsPanel.Controls.Add(_closeButton);
        _buttonsPanel.Controls.Add(_actualSizeButton);
        _buttonsPanel.Controls.Add(_fitButton);
        _buttonsPanel.Dock = System.Windows.Forms.DockStyle.Bottom;
        _buttonsPanel.FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft;
        _buttonsPanel.Location = new System.Drawing.Point(12, 517);
        _buttonsPanel.Name = "_buttonsPanel";
        _buttonsPanel.Padding = new System.Windows.Forms.Padding(0, 6, 0, 0);
        _buttonsPanel.Size = new System.Drawing.Size(616, 31);
        _buttonsPanel.TabIndex = 1;
        //
        // _closeButton
        //
        _closeButton.AutoSize = true;
        _closeButton.DialogResult = System.Windows.Forms.DialogResult.Cancel;
        _closeButton.Location = new System.Drawing.Point(541, 6);
        _closeButton.Margin = new System.Windows.Forms.Padding(0);
        _closeButton.Name = "_closeButton";
        _closeButton.Size = new System.Drawing.Size(75, 25);
        _closeButton.TabIndex = 2;
        _closeButton.Text = "Close";
        _closeButton.UseVisualStyleBackColor = true;
        //
        // _actualSizeButton
        //
        _actualSizeButton.AutoSize = true;
        _actualSizeButton.Enabled = false;
        _actualSizeButton.Location = new System.Drawing.Point(454, 6);
        _actualSizeButton.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
        _actualSizeButton.Name = "_actualSizeButton";
        _actualSizeButton.Size = new System.Drawing.Size(81, 25);
        _actualSizeButton.TabIndex = 1;
        _actualSizeButton.Text = "Actual size";
        _actualSizeButton.UseVisualStyleBackColor = true;
        _actualSizeButton.Click += OnActualSizeClick;
        //
        // _fitButton
        //
        _fitButton.AutoSize = true;
        _fitButton.Enabled = false;
        _fitButton.Location = new System.Drawing.Point(373, 6);
        _fitButton.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
        _fitButton.Name = "_fitButton";
        _fitButton.Size = new System.Drawing.Size(75, 25);
        _fitButton.TabIndex = 0;
        _fitButton.Text = "Fit";
        _fitButton.UseVisualStyleBackColor = true;
        _fitButton.Click += OnFitClick;
        //
        // AttachedImageForm
        //
        AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        CancelButton = _closeButton;
        ClientSize = new System.Drawing.Size(640, 560);
        Controls.Add(_splitContainer);
        Controls.Add(_buttonsPanel);
        MinimizeBox = false;
        MinimumSize = new System.Drawing.Size(320, 280);
        Name = "AttachedImageForm";
        Padding = new System.Windows.Forms.Padding(12);
        ShowIcon = false;
        ShowInTaskbar = false;
        StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
        Text = "Attached image";
        _splitContainer.Panel1.ResumeLayout(false);
        _splitContainer.Panel2.ResumeLayout(false);
        _splitContainer.Panel2.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)_splitContainer).EndInit();
        _splitContainer.ResumeLayout(false);
        _buttonsPanel.ResumeLayout(false);
        _buttonsPanel.PerformLayout();
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private System.Windows.Forms.SplitContainer _splitContainer;
    private CDS.ImageDisplay.WinForms.BitmapDisplay.BitmapDisplayPanel _imagePanel;
    private System.Windows.Forms.Label _noPreviewLabel;
    private System.Windows.Forms.TextBox _descriptionTextBox;
    private System.Windows.Forms.FlowLayoutPanel _buttonsPanel;
    private System.Windows.Forms.Button _closeButton;
    private System.Windows.Forms.Button _actualSizeButton;
    private System.Windows.Forms.Button _fitButton;
}
