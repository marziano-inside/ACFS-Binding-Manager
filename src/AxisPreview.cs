// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.Drawing;
using System.Windows.Forms;
namespace EliteBindingManager {
 public static class AxisMath {
  public static double Clamp(double x,double min,double max){return Math.Max(min,Math.Min(max,x));}
  public static double Normalize(int value,int min,int max){return max<=min?0:Clamp(2.0*((double)value-min)/((double)max-min)-1,-1,1);}
  public static double Apply(double raw,double zone,bool inverted,bool forwardOnly){
   zone=Clamp(zone,0,1);raw=Clamp(raw,-1,1);if(inverted)raw=-raw;
   if(forwardOnly)raw=(raw+1)/2;
   double magnitude=Math.Abs(raw);if(zone>=1||magnitude<=zone)return 0;
   return Math.Sign(raw)*(magnitude-zone)/(1-zone);
  }
  public static bool InZone(double raw,double zone,bool inverted,bool forwardOnly){
   if(inverted)raw=-raw;return (forwardOnly?(raw+1)/2:Math.Abs(raw))<=zone;
  }
 }
 public sealed class AxisPreview : Control {
  double raw,zone;bool available,inverted,forwardOnly;string detail=L.T("Move a bound controller axis to test.");
  static readonly Color bg=Color.FromArgb(15,21,24), track=Color.FromArgb(51,66,70), dead=Color.FromArgb(120,84,38), amber=Color.FromArgb(255,184,99), fg=Color.FromArgb(226,235,230), muted=Color.FromArgb(173,190,183);
  public Color Accent=Color.FromArgb(255,154,53);
  public AxisPreview(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Height=146;MinimumSize=new Size(220,146);Dock=DockStyle.Top;Margin=new Padding(3,5,3,6);BackColor=bg;ForeColor=fg;}
  public void UpdateSample(bool ready,double value,double dz,bool inv,bool forward,string description){
   if(available==ready&&Math.Abs(raw-value)<.00001&&Math.Abs(zone-dz)<.00001&&inverted==inv&&forwardOnly==forward&&detail==description)return;
   available=ready;raw=value;zone=AxisMath.Clamp(dz,0,1);inverted=inv;forwardOnly=forward;detail=description;Invalidate();
  }
  static void Fill(Graphics g,Color c,Rectangle r){if(r.Width>0&&r.Height>0)using(var b=new SolidBrush(c))g.FillRectangle(b,r);}
  void DrawText(Graphics g,string value,int x,int y,int width,Color color,TextFormatFlags alignment=TextFormatFlags.Left){TextRenderer.DrawText(g,value,Font,new Rectangle(x,y,Math.Max(width,1),19),color,alignment|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);}
  int Position(double n,int left,int width){return left+(int)Math.Round(AxisMath.Clamp(n,0,1)*width);}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=e.Graphics;g.Clear(bg);int left=10,width=Math.Max(1,ClientSize.Width-20);
   DrawText(g,L.T("LIVE AXIS TEST"),left,5,width,Accent);
   DrawText(g,L.T("Deadzone ")+zone.ToString("P0"),left,5,width,amber,TextFormatFlags.Right);
   string rawText=available?(forwardOnly?((raw+1)/2).ToString("P1"):raw.ToString("+0.0%;-0.0%;0.0%")):"—";
   DrawText(g,L.T("Physical input"),left,25,width,fg);DrawText(g,rawText,left,25,width,fg,TextFormatFlags.Right);
   int top=48,h=15;Fill(g,track,new Rectangle(left,top,width,h));
   double start=forwardOnly?(inverted?1-zone:0):(1-zone)/2,end=forwardOnly?(inverted?1:zone):(1+zone)/2;
   int x1=Position(start,left,width),x2=Position(end,left,width);Fill(g,dead,new Rectangle(x1,top,x2-x1,h));
   if(!forwardOnly)Fill(g,muted,new Rectangle(Position(.5,left,width),top,1,h));
   if(available){int marker=Position((raw+1)/2,left,width);Fill(g,AxisMath.InZone(raw,zone,inverted,forwardOnly)?amber:Accent,new Rectangle(Math.Max(left,Math.Min(left+width-4,marker-2)),top-3,4,h+6));}
   double effective=AxisMath.Apply(raw,zone,inverted,forwardOnly);
   DrawText(g,L.T("Effective input (estimate)"),left,70,width,fg);DrawText(g,available?effective.ToString("+0.0%;-0.0%;0.0%"):"—",left,70,width,fg,TextFormatFlags.Right);
   top=93;Fill(g,track,new Rectangle(left,top,width,h));int zero=Position(forwardOnly?0:.5,left,width);if(available){int pos=Position(forwardOnly?effective:(effective+1)/2,left,width);Fill(g,Accent,new Rectangle(Math.Min(zero,pos),top,Math.Abs(pos-zero),h));}Fill(g,muted,new Rectangle(zero,top,1,h));
   DrawText(g,available?(AxisMath.InZone(raw,zone,inverted,forwardOnly)?L.T("Inside deadzone · no input"):L.T("Outside deadzone · input active")):detail,left,117,width,available?(AxisMath.InZone(raw,zone,inverted,forwardOnly)?amber:Accent):muted);
  }
 }
}
