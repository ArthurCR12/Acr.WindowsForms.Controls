

namespace AcrFormsTest
{
    partial class Form1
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
            acr_ButtonSk1 = new Acr.WindowsForms.Controls.Controls.Acr_Button.Acr_ButtonSk();
            acr_TextBoxSk1 = new Acr.WindowsForms.Controls.Controls.Acr_TextBox.Acr_TextBoxSk();
            acr_MultiSelectSk1 = new Acr.WindowsForms.Controls.Controls.Acr_Combobox.Acr_MultiSelectSk();
            Lbl_Multi = new Label();
            acr_CardSk1 = new Acr.WindowsForms.Controls.Controls.Acr_Card.Acr_CardSk();
            acr_CardSk2 = new Acr.WindowsForms.Controls.Controls.Acr_Card.Acr_CardSk();
            acr_BadgeSk1 = new Acr.WindowsForms.Controls.Controls.Acr_Badge.Acr_BadgeSk();
            acr_DataGridSk1 = new Acr.WindowsForms.Controls.Controls.Acr_DataGrid.Acr_DataGridSk();
            SuspendLayout();
            // 
            // acr_ButtonSk1
            // 
            acr_ButtonSk1.Font = new Font("Segoe UI", 9.5F);
            acr_ButtonSk1.Location = new Point(449, 12);
            acr_ButtonSk1.Name = "acr_ButtonSk1";
            acr_ButtonSk1.Size = new Size(120, 38);
            acr_ButtonSk1.TabIndex = 0;
            acr_ButtonSk1.Text = "acr_ButtonSk1";
            acr_ButtonSk1.Click += acr_ButtonSk1_Click;
            // 
            // acr_TextBoxSk1
            // 
            acr_TextBoxSk1.Location = new Point(449, 56);
            acr_TextBoxSk1.Name = "acr_TextBoxSk1";
            acr_TextBoxSk1.OnEnterBackColor = Color.FromArgb(233, 239, 253);
            acr_TextBoxSk1.Size = new Size(150, 30);
            acr_TextBoxSk1.TabIndex = 1;
            acr_TextBoxSk1.TabOnEnter = true;
            acr_TextBoxSk1.Text = "acr_TextBoxSk1";
            // 
            // acr_MultiSelectSk1
            // 
            acr_MultiSelectSk1.Font = new Font("Segoe UI", 9.5F);
            acr_MultiSelectSk1.Location = new Point(449, 92);
            acr_MultiSelectSk1.MinimumSize = new Size(120, 38);
            acr_MultiSelectSk1.Name = "acr_MultiSelectSk1";
            acr_MultiSelectSk1.Size = new Size(260, 42);
            acr_MultiSelectSk1.TabIndex = 2;
            acr_MultiSelectSk1.Text = "acr_MultiSelectSk1";
            acr_MultiSelectSk1.SelectionChanged += acr_MultiSelectSk1_SelectionChanged;
            // 
            // Lbl_Multi
            // 
            Lbl_Multi.AutoSize = true;
            Lbl_Multi.Font = new Font("Segoe UI", 14F);
            Lbl_Multi.Location = new Point(727, 109);
            Lbl_Multi.Name = "Lbl_Multi";
            Lbl_Multi.Size = new Size(63, 25);
            Lbl_Multi.TabIndex = 3;
            Lbl_Multi.Text = "label1";
            // 
            // acr_CardSk1
            // 
            acr_CardSk1.AccentColor = Color.Transparent;
            acr_CardSk1.AccentPosition = Acr.WindowsForms.Controls.Controls.Acr_Card.CardAccentPosition.Top;
            acr_CardSk1.BackColor = Color.Navy;
            acr_CardSk1.BorderColor = Color.Yellow;
            acr_CardSk1.CardColor = Color.Navy;
            acr_CardSk1.Font = new Font("Segoe UI", 12F);
            acr_CardSk1.ForeColor = Color.FromArgb(15, 23, 42);
            acr_CardSk1.Hoverable = true;
            acr_CardSk1.Location = new Point(449, 501);
            acr_CardSk1.Name = "acr_CardSk1";
            acr_CardSk1.ShadowColor = Color.Red;
            acr_CardSk1.ShadowSize = 10;
            acr_CardSk1.Size = new Size(320, 180);
            acr_CardSk1.Subtitle = "Teste";
            acr_CardSk1.SvgIcon = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\" height=\"24px\" width=\"24px\" fill=\"#000000\"><path d=\"M6,19H9V13h6v6h3V10L12,5.5L6,10v9ZM4,21V9l8-6l8,6V21H13V15H11v6H4Zm8-8.75Z\"/></svg>";
            acr_CardSk1.TabIndex = 4;
            acr_CardSk1.Text = "acr_CardSk1";
            acr_CardSk1.Title = "Title";
            acr_CardSk1.TitleColor = Color.White;
            // 
            // acr_CardSk2
            // 
            acr_CardSk2.AccentColor = Color.Transparent;
            acr_CardSk2.AccentPosition = Acr.WindowsForms.Controls.Controls.Acr_Card.CardAccentPosition.Top;
            acr_CardSk2.BackColor = Color.Navy;
            acr_CardSk2.BorderColor = Color.Yellow;
            acr_CardSk2.CardColor = Color.Navy;
            acr_CardSk2.Font = new Font("Segoe UI", 12F);
            acr_CardSk2.ForeColor = Color.FromArgb(15, 23, 42);
            acr_CardSk2.Location = new Point(775, 501);
            acr_CardSk2.Name = "acr_CardSk2";
            acr_CardSk2.ShadowColor = Color.Red;
            acr_CardSk2.ShadowSize = 10;
            acr_CardSk2.Size = new Size(320, 180);
            acr_CardSk2.Subtitle = "Teste";
            acr_CardSk2.SvgIcon = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\" height=\"24px\" width=\"24px\" fill=\"#000000\"><path d=\"M6,19H9V13h6v6h3V10L12,5.5L6,10v9ZM4,21V9l8-6l8,6V21H13V15H11v6H4Zm8-8.75Z\"/></svg>";
            acr_CardSk2.TabIndex = 5;
            acr_CardSk2.Text = "acr_CardSk2";
            acr_CardSk2.Title = "Title";
            acr_CardSk2.TitleColor = Color.White;
            // 
            // acr_BadgeSk1
            // 
            acr_BadgeSk1.BadgeHeight = 32;
            acr_BadgeSk1.Closable = true;
            acr_BadgeSk1.Font = new Font("Segoe UI", 8.5F);
            acr_BadgeSk1.IconSize = 25;
            acr_BadgeSk1.Location = new Point(450, 140);
            acr_BadgeSk1.Name = "acr_BadgeSk1";
            acr_BadgeSk1.Size = new Size(149, 32);
            acr_BadgeSk1.Style = Acr.WindowsForms.Controls.Controls.Acr_Badge.BadgeStyle.Solid;
            acr_BadgeSk1.SvgIcon = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\" height=\"24px\" width=\"24px\" fill=\"#000000\"><path d=\"M6,19H9V13h6v6h3V10L12,5.5L6,10v9ZM4,21V9l8-6l8,6V21H13V15H11v6H4Zm8-8.75Z\"/></svg>";
            acr_BadgeSk1.TabIndex = 6;
            acr_BadgeSk1.TabStop = false;
            acr_BadgeSk1.Text = "acr_BadgeSk1";
            acr_BadgeSk1.TextColor = Color.Yellow;
            acr_BadgeSk1.Variant = Acr.WindowsForms.Controls.Controls.Acr_Badge.BadgeVariant.Primary;
            // 
            // acr_DataGridSk1
            // 
            acr_DataGridSk1.Font = new Font("Segoe UI", 9.5F);
            acr_DataGridSk1.Location = new Point(12, 220);
            acr_DataGridSk1.Name = "acr_DataGridSk1";
            acr_DataGridSk1.Size = new Size(541, 275);
            acr_DataGridSk1.TabIndex = 7;
            acr_DataGridSk1.Text = "Categorias";
            acr_DataGridSk1.ZebraRows = true;
            // 
            // Form1
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1107, 693);
            Controls.Add(acr_DataGridSk1);
            Controls.Add(acr_BadgeSk1);
            Controls.Add(acr_CardSk2);
            Controls.Add(acr_CardSk1);
            Controls.Add(Lbl_Multi);
            Controls.Add(acr_MultiSelectSk1);
            Controls.Add(acr_TextBoxSk1);
            Controls.Add(acr_ButtonSk1);
            Name = "Form1";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Form1";
            Load += Form1_Load;
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Acr.WindowsForms.Controls.Controls.Acr_Button.Acr_ButtonSk acr_ButtonSk1;
        private Acr.WindowsForms.Controls.Controls.Acr_TextBox.Acr_TextBoxSk acr_TextBoxSk1;
        private Acr.WindowsForms.Controls.Controls.Acr_Combobox.Acr_MultiSelectSk acr_MultiSelectSk1;
        private Label Lbl_Multi;
        private Acr.WindowsForms.Controls.Controls.Acr_Card.Acr_CardSk acr_CardSk1;
        private Acr.WindowsForms.Controls.Controls.Acr_Card.Acr_CardSk acr_CardSk2;
        private Acr.WindowsForms.Controls.Controls.Acr_Badge.Acr_BadgeSk acr_BadgeSk1;
        private Acr.WindowsForms.Controls.Controls.Acr_DataGrid.Acr_DataGridSk acr_DataGridSk1;
    }
}
