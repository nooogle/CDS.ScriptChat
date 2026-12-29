namespace CDS.ScriptChat.WinForms;

partial class AttachedImageView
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

            // A picture box does not dispose the picture it was given.
            var picture = _pictureBox.Image;
            _pictureBox.Image = null;
            picture?.Dispose();
            components?.Dispose();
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
        _layout = new System.Windows.Forms.TableLayoutPanel();
        _picturePanel = new System.Windows.Forms.Panel();
        _pictureBox = new System.Windows.Forms.PictureBox();
        _noPreviewLabel = new System.Windows.Forms.Label();
        _descriptionLabel = new CDS.ScriptChat.WinForms.ClippedLabel();
        _buttonsPanel = new System.Windows.Forms.FlowLayoutPanel();
        _removeButton = new System.Windows.Forms.Button();
        _showDescriptionButton = new System.Windows.Forms.Button();
        _toolTip = new System.Windows.Forms.ToolTip(components);
        _layout.SuspendLayout();
        _picturePanel.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)_pictureBox).BeginInit();
        _buttonsPanel.SuspendLayout();
        SuspendLayout();
        //
        // _layout
        //
        _layout.AutoSize = true;
        _layout.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
        _layout.ColumnCount = 3;
        _layout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
        _layout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
        _layout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
        _layout.Controls.Add(_picturePanel, 0, 0);
        _layout.Controls.Add(_descriptionLabel, 1, 0);
        _layout.Controls.Add(_buttonsPanel, 2, 0);
        _layout.Location = new System.Drawing.Point(0, 0);
        _layout.Margin = new System.Windows.Forms.Padding(0);
        _layout.Name = "_layout";
        _layout.RowCount = 1;
        _layout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
        _layout.Size = new System.Drawing.Size(236, 60);
        _layout.TabIndex = 0;
        //
        // _picturePanel
        //
        _picturePanel.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
        _picturePanel.Controls.Add(_pictureBox);
        _picturePanel.Controls.Add(_noPreviewLabel);
        _picturePanel.Location = new System.Drawing.Point(0, 0);
        _picturePanel.Margin = new System.Windows.Forms.Padding(0);
        _picturePanel.Name = "_picturePanel";
        _picturePanel.Size = new System.Drawing.Size(80, 60);
        _picturePanel.TabIndex = 0;
        //
        // _pictureBox
        //
        _pictureBox.AccessibleName = "Attached image";
        _pictureBox.Dock = System.Windows.Forms.DockStyle.Fill;
        _pictureBox.Location = new System.Drawing.Point(0, 0);
        _pictureBox.Name = "_pictureBox";
        _pictureBox.Size = new System.Drawing.Size(78, 58);
        _pictureBox.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
        _pictureBox.TabIndex = 0;
        _pictureBox.TabStop = false;
        _pictureBox.Click += OnShowDescriptionClick;
        //
        // _noPreviewLabel
        //
        _noPreviewLabel.Dock = System.Windows.Forms.DockStyle.Fill;
        _noPreviewLabel.Location = new System.Drawing.Point(0, 0);
        _noPreviewLabel.Name = "_noPreviewLabel";
        _noPreviewLabel.Size = new System.Drawing.Size(78, 58);
        _noPreviewLabel.TabIndex = 1;
        _noPreviewLabel.Text = "No preview";
        _noPreviewLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        _noPreviewLabel.Visible = false;
        _noPreviewLabel.Click += OnShowDescriptionClick;
        //
        // _descriptionLabel
        //
        _descriptionLabel.AutoSize = true;
        _descriptionLabel.Cursor = System.Windows.Forms.Cursors.Hand;
        _descriptionLabel.Location = new System.Drawing.Point(84, 0);
        _descriptionLabel.Margin = new System.Windows.Forms.Padding(4, 0, 0, 0);
        _descriptionLabel.MaximumSize = new System.Drawing.Size(124, 60);
        _descriptionLabel.Name = "_descriptionLabel";
        _descriptionLabel.Size = new System.Drawing.Size(124, 45);
        _descriptionLabel.TabIndex = 1;
        _descriptionLabel.Text = "What the model is told about the image";
        _descriptionLabel.UseMnemonic = false;
        _descriptionLabel.Click += OnShowDescriptionClick;
        //
        // _buttonsPanel
        //
        _buttonsPanel.AutoSize = true;
        _buttonsPanel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
        _buttonsPanel.Controls.Add(_removeButton);
        _buttonsPanel.Controls.Add(_showDescriptionButton);
        _buttonsPanel.FlowDirection = System.Windows.Forms.FlowDirection.TopDown;
        _buttonsPanel.Location = new System.Drawing.Point(210, 0);
        _buttonsPanel.Margin = new System.Windows.Forms.Padding(2, 0, 0, 0);
        _buttonsPanel.Name = "_buttonsPanel";
        _buttonsPanel.Size = new System.Drawing.Size(24, 50);
        _buttonsPanel.TabIndex = 2;
        _buttonsPanel.WrapContents = false;
        //
        // _removeButton
        //
        _removeButton.AccessibleName = "Remove image";
        _removeButton.Location = new System.Drawing.Point(0, 0);
        _removeButton.Margin = new System.Windows.Forms.Padding(0);
        _removeButton.Name = "_removeButton";
        _removeButton.Size = new System.Drawing.Size(24, 24);
        _removeButton.TabIndex = 0;
        _removeButton.Text = "✕";
        _toolTip.SetToolTip(_removeButton, "Remove this image");
        _removeButton.UseVisualStyleBackColor = true;
        _removeButton.Click += OnRemoveButtonClick;
        //
        // _showDescriptionButton
        //
        _showDescriptionButton.AccessibleName = "Show the whole description";
        _showDescriptionButton.Location = new System.Drawing.Point(0, 26);
        _showDescriptionButton.Margin = new System.Windows.Forms.Padding(0, 2, 0, 0);
        _showDescriptionButton.Name = "_showDescriptionButton";
        _showDescriptionButton.Size = new System.Drawing.Size(24, 24);
        _showDescriptionButton.TabIndex = 1;
        _showDescriptionButton.Text = "…";
        _toolTip.SetToolTip(_showDescriptionButton, "Show the whole description");
        _showDescriptionButton.UseVisualStyleBackColor = true;
        _showDescriptionButton.Click += OnShowDescriptionClick;
        //
        // AttachedImageView
        //
        AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
        Controls.Add(_layout);
        Margin = new System.Windows.Forms.Padding(3, 0, 5, 4);
        Name = "AttachedImageView";
        Size = new System.Drawing.Size(236, 60);
        _layout.ResumeLayout(false);
        _layout.PerformLayout();
        _picturePanel.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)_pictureBox).EndInit();
        _buttonsPanel.ResumeLayout(false);
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private System.Windows.Forms.TableLayoutPanel _layout;
    private System.Windows.Forms.Panel _picturePanel;
    private System.Windows.Forms.PictureBox _pictureBox;
    private System.Windows.Forms.Label _noPreviewLabel;
    private CDS.ScriptChat.WinForms.ClippedLabel _descriptionLabel;
    private System.Windows.Forms.FlowLayoutPanel _buttonsPanel;
    private System.Windows.Forms.Button _removeButton;
    private System.Windows.Forms.Button _showDescriptionButton;
    private System.Windows.Forms.ToolTip _toolTip;
}
