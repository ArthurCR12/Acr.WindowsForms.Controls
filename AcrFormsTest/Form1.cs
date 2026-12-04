using Acr.WindowsForms.Controls.Controls.Acr_Badge;
using Acr.WindowsForms.Controls.Controls.Acr_DataGrid;
using Acr.WindowsForms.Controls.Controls.Acr_Toast;

namespace AcrFormsTest
{
    public partial class Form1 : Form
    {
        List<Categoria> categorias = new List<Categoria>
            {
                new() { Id = 1, Nome = "Bebidas" },
                new() { Id = 2, Nome = "Limpeza" },
                new() { Id = 3, Nome = "Alimentos" }
            };

        public Form1()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {

        }

        private void acr_ButtonSk1_Click(object sender, EventArgs e)
        {

            Acr_ToastSk.Show("No Form!", "Titulo", ToastType.Info, this);
            Acr_ToastSk.Show("Hello, World!");
            Acr_ToastSk.Show("Hello, World!", "Titulo");
            Acr_ToastSk.Show("Hello, World!", "Titulo", ToastType.Success);
            Acr_ToastSk.Show("Hello, World!", "Titulo", ToastType.Error);
            Acr_ToastSk.Show("Hello, World!", "Titulo", ToastType.Warning);
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            var ativo = new Acr_BadgeSk { Text = "Ativo", Variant = BadgeVariant.Success, ShowDot = true, Location = new Point(10, 10) };
            var pendente = new Acr_BadgeSk { Text = "Pendente", Variant = BadgeVariant.Warning, Location = new Point(10, 40) };
            var cancelado = new Acr_BadgeSk { Text = "Cancelado", Variant = BadgeVariant.Danger, Style = BadgeStyle.Solid, Location = new Point(10, 70) };

            var tag = new Acr_BadgeSk { Text = "Eletrônicos", Closable = true, Location = new Point(10, 100) };
            tag.CloseClick += (s, e) => tag.Dispose();

            this.Controls.Add(ativo);
            this.Controls.Add(pendente);
            this.Controls.Add(cancelado);
            this.Controls.Add(tag);

            acr_MultiSelectSk1.DataSource = categorias;
            acr_MultiSelectSk1.DisplayMember = nameof(Categoria.Nome); // texto mostrado
            acr_MultiSelectSk1.ValueMember = nameof(Categoria.Id);     // valor que você lê depois
            acr_DataGridSk1.DataSource = categorias;
        }

        private void acr_MultiSelectSk1_SelectionChanged(object sender, EventArgs e)
        {
            var objetos = acr_MultiSelectSk1.SelectedItems.Cast<Categoria>().ToList();
            Lbl_Multi.Text = $"Selecionados: {string.Join(", ", objetos.Select(x => x.Nome))}";
        }
    }
}

public class Categoria
{
    public int Id { get; set; }
    public string Nome { get; set; }
}