namespace ePostIt;

partial class NoteForm
{
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    ///  Clean up any resources being used.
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

    #region Windows Form Designer generated code

    /// <summary>
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        messageTextBox = new NoteTextBox();
        deleteLabel = new Label();
        toolTip = new ToolTip(components);
        SuspendLayout();
        //
        // deleteLabel
        //
        // Sits on top of the textbox's bottom-right corner, just left of its scrollbar.
        deleteLabel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        deleteLabel.BackColor = SystemColors.Window;
        deleteLabel.Cursor = Cursors.Hand;
        deleteLabel.ForeColor = SystemColors.GrayText;
        deleteLabel.Location = new Point(169, 116);
        deleteLabel.Name = "deleteLabel";
        deleteLabel.Size = new Size(20, 20);
        deleteLabel.TabIndex = 1;
        deleteLabel.TextAlign = ContentAlignment.MiddleCenter;
        toolTip.SetToolTip(deleteLabel, "Delete note");
        //
        // messageTextBox
        //
        messageTextBox.Dock = DockStyle.Fill;
        messageTextBox.Multiline = true;
        messageTextBox.Name = "messageTextBox";
        messageTextBox.ScrollBars = ScrollBars.Vertical;
        messageTextBox.TabIndex = 0;
        //
        // NoteForm
        //
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(210, 140);
        MinimumSize = new Size(210, 140);
        MaximumSize = new Size(400, 300);
        Controls.Add(deleteLabel);
        Controls.Add(messageTextBox);
        FormBorderStyle = FormBorderStyle.None;
        ControlBox = false;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "NoteForm";
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Text = "Note";
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private NoteTextBox messageTextBox;
    private Label deleteLabel;
    private ToolTip toolTip;
}
