using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

namespace NEXUS.WindowsForms {
public sealed class SurvivalForm : Form {
 readonly System.Windows.Forms.Timer timer = new() { Interval = 20 };
 readonly HashSet<Keys> keys = new();
 readonly Random random = new(42);
 readonly PointF[] sites = {new(550,220),new(950,530),new(1450,250),new(1800,750)};
 readonly bool[] done = new bool[4];
 readonly List<PointF> debris = new();
 PointF player = new(120,120), enemy = new(700,300), aim;
 int mode, active, hp=100, foe=100, ammo=40, kits=3, crystals, cooldown, hurt, repair;
 int[] circuit = {2,0,3,1};
 string message="WASD: explorar | E: interactuar";
 public bool Completed { get; private set; }
 public SurvivalForm(int encounter = 0) {
 mode=encounter; if(mode!=0) {player=new(230,330);enemy=new(800,330);}
 Text="NEXUS 7.0 | Protocolo de supervivencia"; ClientSize=new Size(1100,700);
 MinimumSize=new Size(800,500); DoubleBuffered=true; KeyPreview=true; BackColor=Color.Black;
 for(int i=0;i<450;i++) debris.Add(new PointF(random.Next(2200),random.Next(1200)));
 KeyDown += (_,e)=>{if(keys.Add(e.KeyCode)) Action(e.KeyCode);};
 KeyUp += (_,e)=>keys.Remove(e.KeyCode);
 Deactivate += (_,_)=>keys.Clear();
 MouseMove += (_,e)=>aim=new PointF(e.X*1100f/ClientSize.Width,e.Y*700f/ClientSize.Height);
 MouseDown += (_,e)=>{aim=new PointF(e.X*1100f/ClientSize.Width,e.Y*700f/ClientSize.Height); if(mode==1) Shoot();};
 timer.Tick += (_,_)=>TickGame(); timer.Start(); FormClosed += (_,_)=>timer.Dispose();
 }
 float Dist(PointF a,PointF b)=>MathF.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));
 void Action(Keys k) {
 if(k==Keys.Escape){Close();return;}
 if(k==Keys.H && kits>0 && hp<100){kits--;hp=Math.Min(100,hp+35);}
 if(mode==3 && k==Keys.R){Close();return;}
 if(mode==0 && k==Keys.E) for(int i=0;i<sites.Length;i++) if(!done[i]&&Dist(player,sites[i])<95){active=i;mode=i%2==0?1:2;foe=100;enemy=new(800,330);player=new(230,330);repair=0;message="";break;}
 if(mode==1 && k==Keys.Space && Dist(player,enemy)<95){foe-=25;cooldown=15;}
 if(mode==1 && k==Keys.R && ammo<10){ammo+=10;message="Reserva de emergencia recuperada";}
 if(mode==2 && k>=Keys.D1 && k<=Keys.D4){if((int)k-(int)Keys.D1==circuit[repair]){repair++;if(repair==4) Win();}else{repair=0;hp=Math.Max(0,hp-8);message="Sobrecarga: -8 vida";}}
 }
 void Win(){if(mode!=0){Completed=true; DialogResult=DialogResult.OK; Close(); return;}done[active]=true;crystals++;ammo+=12;mode=0;player=new(sites[active].X-100,sites[active].Y);message=crystals==4?"SECTOR ASEGURADO":"Objetivo resuelto. Cristal recuperado.";}
 void Shoot(){if(cooldown>0||ammo<=0||hp<=0)return;ammo--;cooldown=12;if(Dist(aim,enemy)<55)foe-=20;message="Pulso de plasma";}
 void TickGame(){
 if(cooldown>0)cooldown--;if(hurt>0)hurt--;
 if(hp<=0){mode=3;Invalidate();return;}
 if(mode<=1){float speed=keys.Contains(Keys.ShiftKey)?6:3;
 float dx=(keys.Contains(Keys.D)?1:0)-(keys.Contains(Keys.A)?1:0),dy=(keys.Contains(Keys.S)?1:0)-(keys.Contains(Keys.W)?1:0);
 player=new(Math.Clamp(player.X+dx*speed,35,mode==0?2165:1065),Math.Clamp(player.Y+dy*speed,mode==0?35:130,mode==0?1165:620));
 if(mode==1){if(foe<=0)Win();else {float d=Dist(player,enemy);if(d>45)enemy=new(enemy.X+(player.X-enemy.X)/d*1.7f,enemy.Y+(player.Y-enemy.Y)/d*1.7f);else if(hurt==0){hp=Math.Max(0,hp-9);hurt=35;}}}}
 Invalidate();}
 void Label(Graphics g,string s,float x,float y,float size=16){using var f=new Font("Segoe UI",size,FontStyle.Bold);g.DrawString(s,f,Brushes.White,x,y);}
 void Bar(Graphics g,float x,float y,int value,Color color){g.FillRectangle(Brushes.DarkSlateGray,x,y,200,14);using var b=new SolidBrush(color);g.FillRectangle(b,x,y,Math.Clamp(value,0,100)*2,14);}
 void Actor(Graphics g,PointF p,bool hostile){g.FillEllipse(Brushes.Black,p.X-25,p.Y+12,50,17);using var b=new LinearGradientBrush(new RectangleF(p.X-22,p.Y-30,44,60),hostile?Color.OrangeRed:Color.LightSteelBlue,Color.FromArgb(25,35,45),45);g.FillEllipse(b,p.X-22,p.Y-30,44,60);g.FillEllipse(hostile?Brushes.Orange:Brushes.Cyan,p.X-12,p.Y-22,24,9);if(!hostile)g.FillRectangle(Brushes.SlateGray,p.X+15,p.Y-5,28,10);}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.ScaleTransform(ClientSize.Width/1100f,ClientSize.Height/700f);g.SmoothingMode=SmoothingMode.AntiAlias;
 using var bg=new LinearGradientBrush(new Rectangle(0,0,1100,700),Color.FromArgb(8,15,24),Color.FromArgb(45,57,65),90);g.FillRectangle(bg,0,0,1100,700);
 if(mode==0||mode==1){var state=g.Save();if(mode==0)g.TranslateTransform(-Math.Clamp(player.X-550,0,1100),-Math.Clamp(player.Y-350,0,500));
 int w=mode==0?2200:1100,h=mode==0?1200:700;
 using var pen=new Pen(Color.FromArgb(50,100,120,130),2);
 for(int x=0;x<w;x+=80)g.DrawLine(pen,x,0,x,h);for(int y=0;y<h;y+=80)g.DrawLine(pen,0,y,w,y);
 foreach(var p in debris){if(p.X<w&&p.Y<h){g.FillRectangle(Brushes.DarkSlateGray,p.X,p.Y,24,8);g.DrawLine(Pens.Gray,p.X,p.Y,p.X+24,p.Y);}}
 if(mode==0){for(int i=0;i<sites.Length;i++){var p=sites[i];using var b=new SolidBrush(done[i]?Color.SeaGreen:i%2==0?Color.IndianRed:Color.Teal);g.FillEllipse(b,p.X-36,p.Y-36,72,72);g.DrawEllipse(Pens.LightGray,p.X-43,p.Y-43,86,86);Label(g,done[i]?"RESUELTO":i%2==0?"HOSTIL":"REACTOR",p.X-55,p.Y+48,12);if(!done[i]&&Dist(player,p)<95)Label(g,"E: entrar",p.X-45,p.Y-65,12);}}
 else {Actor(g,enemy,true);if(cooldown>8)g.DrawLine(Pens.Cyan,player,aim);}
 Actor(g,player,false);g.Restore(state);
 }else if(mode==2){Label(g,"TERMINAL DE REPARACIÓN",310,170,28);Label(g,"Conecta los módulos en el orden indicado: 3 - 1 - 4 - 2",220,240,18);for(int i=0;i<4;i++){g.FillRectangle(i<repair?Brushes.SeaGreen:Brushes.DarkSlateGray,240+i*160,330,130,110);Label(g,(i+1).ToString(),290+i*160,360,30);}Label(g,"Pulsa las teclas numéricas 1 a 4. Progreso: "+repair+"/4",250,490);}
 else {Label(g,"AGENTE CAÍDO",380,270,36);Label(g,"R: reintentar",460,350,22);}
 g.FillRectangle(Brushes.Black,0,0,1100,105);Label(g,"NEXUS / "+(mode==1?"COMBATE":mode==2?"REPARACIÓN":"EXPLORACIÓN"),20,8,20);Label(g,"VIDA "+hp,20,44,12);Bar(g,20,70,hp,Color.LimeGreen);Label(g,"MUNICIÓN "+ammo+"   BOTIQUINES "+kits+"   CRISTALES "+crystals+"/4",270,55,15);
 if(mode==1){Label(g,"HOSTIL "+Math.Max(0,foe),870,20,12);Bar(g,870,45,foe,Color.OrangeRed);}
 g.FillRectangle(Brushes.Black,0,645,1100,55);Label(g,mode==1?"WASD / Shift / Mouse: disparar / Espacio: espada / H: curar / R: reserva":mode==2?"1-4: conectar / H: curar / Esc: retirada":"WASD: mover / Shift: correr / E: entrar / H: curar / Esc: salir",15,650,13);Label(g,message,15,675,11);
 }
}
}