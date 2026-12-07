using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NEXUS.WindowsForms;

public sealed class NexusEncounterForm : Form
{
    readonly bool combat;
    readonly Random rng = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 100 };
    readonly ProgressBar life = new() { Maximum = 100, Value = 100, Dock = DockStyle.Fill };
    readonly ProgressBar target = new() { Maximum = 100, Value = 100, Dock = DockStyle.Fill };
    readonly Label status = new() { Dock = DockStyle.Fill, ForeColor = Color.White, TextAlign = ContentAlignment.MiddleCenter };
    readonly Panel arena = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(8,20,36) };
    int hp = 100, enemy = 100, ammo = 6, kits = 2, shield = 40, step, phase, flash, cooldown;
    int[] sequence = new int[4];
    bool scanned, defending;
    public NexusEncounterForm(bool combat)
    {
        this.combat = combat;
        Text = combat ? "NEXUS // CENTINELA HOSTIL" : "NEXUS // REACTOR INESTABLE";
        Size = new Size(1000, 690); MinimumSize = new Size(760, 550);
        StartPosition = FormStartPosition.CenterParent; BackColor = Color.FromArgb(9,18,32);
        Font = new Font("Segoe UI", 11); KeyPreview = true;
        for (int i=0;i<sequence.Length;i++) sequence[i]=rng.Next(1,4);
        var layout = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=5, Padding=new Padding(16) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 65));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        var labels = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=2 };
        labels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50)); labels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        labels.Controls.Add(new Label { Text="EXPLORADOR / VIDA", ForeColor=Color.Cyan, Dock=DockStyle.Fill },0,0);
        labels.Controls.Add(new Label { Text=combat?"CENTINELA / VIDA":"REACTOR / INESTABILIDAD", ForeColor=Color.OrangeRed, Dock=DockStyle.Fill },1,0);
        var bars = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=2 };
        bars.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50)); bars.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        bars.Controls.Add(life,0,0); bars.Controls.Add(target,1,0);
        var actions = new FlowLayoutPanel { Dock=DockStyle.Fill, AutoScroll=true };
        void Add(string name, Action action) {
            var b=new Button { Text=name, Width=140, Height=40, FlatStyle=FlatStyle.Flat, BackColor=Color.FromArgb(25,65,85), ForeColor=Color.White };
            b.Click+=(_,_)=>action(); actions.Controls.Add(b);
        }
        if(combat) { Add("Disparar [E]",Fire); Add("Escudo [Q]",Guard); Add("Recargar [R]",Reload); Add("Esquivar [F]",Dodge); }
        else { Add("Escanear [E]",Scan); for(int i=1;i<=3;i++){int n=i;Add("Circuito "+n,()=>Repair(n));} }
        Add("Kit médico [H]",Heal); Add("Retirarse",()=>Close());
        layout.Controls.Add(labels,0,0);layout.Controls.Add(bars,0,1);layout.Controls.Add(arena,0,2);layout.Controls.Add(status,0,3);layout.Controls.Add(actions,0,4);
        Controls.Add(layout);
        arena.Paint+=Draw;
        timer.Tick+=(_,_)=>{phase++;if(flash>0)flash--;if(cooldown>0)cooldown--;if(phase%25==0)Damage(combat?14:8);arena.Invalidate();};
        Shown+=(_,_)=>{UpdateHud(combat?"Neutraliza al centinela.":"Escanea el reactor y conecta los circuitos en orden.");timer.Start();};
        FormClosed+=(_,_)=>timer.Dispose();
        KeyDown+=(_,e)=>{switch(e.KeyCode){case Keys.E:if(combat)Fire();else Scan();break;case Keys.Q:if(combat)Guard();break;case Keys.R:if(combat)Reload();break;case Keys.F:if(combat)Dodge();break;case Keys.H:Heal();break;case Keys.D1:if(!combat)Repair(1);break;case Keys.D2:if(!combat)Repair(2);break;case Keys.D3:if(!combat)Repair(3);break;case Keys.Escape:Close();break;default:return;}e.SuppressKeyPress=true;};
    }
    void UpdateHud(string message){life.Value=hp;target.Value=enemy;status.Text=message+"\nVIDA "+hp+"%  |  "+(combat?"MUNICIÓN "+ammo+"/6  |  ESCUDO "+shield:"CIRCUITOS "+step+"/4")+"  |  KITS "+kits;arena.Invalidate();}
    void Damage(int amount){if(defending){amount=Math.Max(0,amount-shield);shield=Math.Max(0,shield-14);defending=false;}hp=Math.Max(0,hp-amount);UpdateHud("Impacto recibido.");if(hp==0){timer.Stop();MessageBox.Show(this,"Encuentro fallido. Puedes volver a intentarlo.");Close();}}
    bool Ready()=>hp>0&&enemy>0&&cooldown==0;
    void Fire(){if(!Ready())return;if(ammo==0){UpdateHud("Recarga el rifle.");return;}ammo--;cooldown=4;flash=4;enemy=Math.Max(0,enemy-20);UpdateHud("Pulso de plasma.");if(enemy==0)Win();}
    void Guard(){if(!Ready())return;defending=true;cooldown=3;UpdateHud("Escudo preparado para el próximo impacto.");}
    void Dodge(){if(!Ready())return;phase=0;cooldown=8;UpdateHud("Maniobra evasiva.");}
    void Reload(){if(!Ready())return;ammo=6;cooldown=10;UpdateHud("Rifle recargado.");}
    void Heal(){if(!Ready()||kits==0||hp==100)return;kits--;hp=Math.Min(100,hp+35);cooldown=5;UpdateHud("Kit médico aplicado.");}
    void Scan(){if(!Ready())return;scanned=true;UpdateHud("Secuencia detectada: "+string.Join(" → ",sequence));}
    void Repair(int n){if(!Ready())return;if(!scanned){UpdateHud("Usa el escáner primero.");return;}cooldown=3;if(sequence[step]!=n){Damage(12);return;}step++;enemy=100-step*25;UpdateHud("Circuito conectado. Secuencia: "+string.Join(" → ",sequence));if(enemy==0)Win();}
    void Win(){timer.Stop();DialogResult=DialogResult.OK;Close();}
    void Draw(object? sender,PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;int w=arena.Width,h=arena.Height;if(w<2||h<2)return;
        using var bg=new LinearGradientBrush(new Rectangle(0,0,w,h),Color.FromArgb(8,16,33),Color.FromArgb(35,66,82),90f);g.FillRectangle(bg,0,0,w,h);
        using var grid=new Pen(Color.FromArgb(65,90,140,160),2);for(int i=0;i<w;i+=80){g.DrawLine(grid,i,0,i,h);g.DrawLine(grid,w/2,h/2,i,h);}g.DrawLine(grid,0,h*3/4,w,h*3/4);
        int x=w/4,y=h/2;g.FillEllipse(Brushes.Black,x-40,y+65,80,15);g.FillRectangle(Brushes.SlateGray,x-23,y-8,46,62);g.FillEllipse(Brushes.LightSteelBlue,x-24,y-55,48,48);g.FillRectangle(Brushes.Cyan,x-15,y-40,33,12);g.FillRectangle(Brushes.LightSlateGray,x-22,y+48,17,28);g.FillRectangle(Brushes.LightSlateGray,x+5,y+48,17,28);g.FillRectangle(Brushes.DarkSlateGray,x+18,y+5,65,16);g.FillRectangle(Brushes.Cyan,x+65,y+7,18,5);
        int tx=w*3/4;using var glow=new Pen(combat?Color.OrangeRed:Color.Cyan,4);g.DrawEllipse(glow,tx-65,y-65,130,130);
        if(combat){g.FillRectangle(Brushes.DimGray,tx-40,y-38,80,95);g.FillRectangle(Brushes.OrangeRed,tx-28,y-20,56,9);g.FillEllipse(Brushes.Red,tx-13,y+10,26,26);}
        else{for(int i=0;i<3;i++)g.DrawEllipse(glow,tx-22-i*13,y-22-i*13,44+i*26,44+i*26);g.FillEllipse(Brushes.Aqua,tx-15,y-15,30,30);}
        if(flash>0){using var beam=new Pen(Color.Cyan,6);g.DrawLine(beam,x+83,y+10,tx-40,y+10);}
        if(defending)g.DrawEllipse(Pens.Cyan,x-55,y-65,110,145);
    }
}
