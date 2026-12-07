namespace NEXUS.WindowsForms
{
    public partial class FrmMenuPrincipal : Form
    {
        public FrmMenuPrincipal()
        {
            InitializeComponent();
            Controls.Clear();
            BackColor = Color.FromArgb(9,19,32);
            ClientSize = new Size(900,580);
            var panel = new FlowLayoutPanel { Dock=DockStyle.Fill, FlowDirection=FlowDirection.TopDown, WrapContents=false, Padding=new Padding(220,65,0,0) };
            panel.Controls.Add(new Label { Text="NEXUS 7.0", ForeColor=Color.Cyan, Font=new Font("Segoe UI",36,FontStyle.Bold), Size=new Size(460,100) });
            void Add(string text, Action action) {
                var b=new Button { Text=text, Size=new Size(440,60), BackColor=Color.FromArgb(20,44,64), ForeColor=Color.White, FlatStyle=FlatStyle.Flat, Font=new Font("Segoe UI",14,FontStyle.Bold) };
                b.Click += (_,_)=>action(); panel.Controls.Add(b);
            }
            Add("INICIAR SUPERVIVENCIA",()=>{using var game=new SurvivalForm(); Hide(); try {game.ShowDialog();} finally {Show();}});
            Add("CONTROLES",()=>MessageBox.Show("WASD: mover | E: interactuar | Mouse: disparar | H: curar | ESC: volver"));
            Add("MISION",()=>MessageBox.Show("Recupera cuatro cristales derrotando enemigos y reparando reactores."));
            Add("SALIR",()=>Close());
            Controls.Add(panel);
        }

        private void Form1_Load(object sender, EventArgs e)
        {

        }

        private void label1_Click(object sender, EventArgs e)
        {

        }

        private void button3_Click(object sender, EventArgs e)
        {

        }

        private void btnNombre_Click(object sender, EventArgs e)
        {

        }
    }
}
