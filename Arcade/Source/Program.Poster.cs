using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal partial class Program
{
	private class Poster : Button
	{
		public Entry Game;

		public Image Art;

		public Image IconArt;

		public bool Chosen;

		public bool Fav;

		public bool ArtworkLoaded;
		public int ArtworkVersion;

		private string availability;
		private bool compact;
		private bool Hovered;

		public Poster(Entry e)
		{
			AccessibleRole = AccessibleRole.PushButton;
			AccessibleDescription = "Selecciona la ficha. Para jugar, pulsa Entrar o usa el botón Jugar.";
			AccessibleDefaultActionDescription = "Seleccionar ficha";
			Bind(e, "", false);
			Cursor = Cursors.Hand;
			base.FlatStyle = FlatStyle.Flat;
			base.FlatAppearance.BorderSize = 0;
			base.UseMnemonic = false;
			DoubleBuffered = true;
			SetStyle(ControlStyles.StandardDoubleClick, true);
			base.Margin = new Padding(0, 0, 15, 16);
		}

		public void Bind(Entry entry, string state, bool isCompact)
		{
			bool selectionChanged = Chosen;
			ReleaseArtwork();
			Game = entry;
			Text = entry.id == "tp-dolphin" ? "Zelda: Twilight Princess" : entry.title;
			availability = state;
			compact = isCompact;
			Chosen = false;
			Fav = false;
			AnnouncePresentation(selectionChanged);
			Invalidate();
		}

		public void RefreshPresentation(string state, bool isCompact)
		{
			if (compact == isCompact && availability == state) return;
			compact = isCompact;
			availability = state;
			AnnouncePresentation(false);
			Invalidate();
		}

		public void SetPresentation(bool chosen, bool favorite)
		{
			if (Chosen == chosen && Fav == favorite) return;
			bool selectionChanged = Chosen != chosen;
			Chosen = chosen;
			Fav = favorite;
			AnnouncePresentation(selectionChanged);
			Invalidate();
		}

		protected override AccessibleObject CreateAccessibilityInstance() => new PosterAccessibleObject(this);

		private sealed class PosterAccessibleObject : ButtonBase.ButtonBaseAccessibleObject
		{
			private readonly Poster poster;

			public PosterAccessibleObject(Poster poster) : base(poster)
			{
				this.poster = poster;
			}

			public override AccessibleStates State => poster.Chosen ? base.State | AccessibleStates.Selected : base.State;
		}

		private void AnnouncePresentation(bool selectionChanged)
		{
			string name = PosterAccessibilityText(Text, Game.system, availability, Chosen, Fav);
			if (!String.Equals(AccessibleName, name, StringComparison.Ordinal))
			{
				AccessibleName = name;
				if (IsHandleCreated)
					AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
			}
			if (selectionChanged && IsHandleCreated)
				AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
		}

		private string VisualState
		{
			get
			{
				string state = availability switch
				{
					"Ruta comprobada" => "✓ " + availability,
					"Arranque pendiente" => "! " + availability,
					"No instalado" => "– " + availability,
					_ => availability
				};
				return Chosen ? String.IsNullOrEmpty(state) ? "Seleccionado" : "Seleccionado · " + state : state;
			}
		}

		private void DrawPlatform(Graphics graphics, Rectangle area, int dpi)
		{
			if (String.IsNullOrWhiteSpace(Game.system) || area.Width < Px(90, dpi)) return;
			using Font font = Typeface(7.5f, FontStyle.Bold);
			int maximum = area.Width - Px(Fav ? 48 : 22, dpi);
			int width = Math.Min(maximum, TextRenderer.MeasureText(Game.system, font).Width + Px(9, dpi));
			var badge = new Rectangle(area.Left + Px(8, dpi), area.Top + Px(8, dpi), width, Px(20, dpi));
			using var fill = new SolidBrush(GBack);
			graphics.FillRectangle(fill, badge);
			if (ArcadeHighContrast)
			{
				using var border = new Pen(GInk);
				graphics.DrawRectangle(border, badge);
			}
			TextRenderer.DrawText(graphics, Game.system, font, badge, GInk, TextFormatFlags.HorizontalCenter |
				TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
		}

		public void ReleaseArtwork()
		{
			ArtworkVersion++;
			Art?.Dispose();
			IconArt?.Dispose();
			Art = null;
			IconArt = null;
			ArtworkLoaded = false;
		}

		protected override bool IsInputKey(Keys keyData)
		{
			// Let the shelf handle directional navigation across virtual rows.
			switch (keyData & Keys.KeyCode)
			{
				case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down:
					return false;
				default: return base.IsInputKey(keyData);
			}
		}

		protected override void OnMouseEnter(EventArgs e)
		{
			base.OnMouseEnter(e);
			Hovered = true;
			Invalidate();
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			Hovered = false;
			Invalidate();
		}

		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			Invalidate();
		}

		protected override void OnLostFocus(EventArgs e)
		{
			base.OnLostFocus(e);
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.Clear(GBack);
			if (base.Width < 66 || base.Height < 32)
			{
				return;
			}
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
			int dpi = Dpi(this);
			Func<int, int> func = (int n) => Px(n, dpi);
			Rectangle rectangle = new Rectangle(func(1), func(1), base.Width - func(3), base.Height - func(3));
			if (compact)
			{
				using GraphicsPath outline = RoundRect(rectangle, func(7));
				using SolidBrush fill = new SolidBrush(!ArcadeHighContrast && (Hovered || Chosen) ? Color.FromArgb(65, 49, 82) : GPanel);
				using Pen edge = new Pen(Focused || Chosen ? GAccent : GEdge, Focused ? 2 : 1);
				using Font itemTitle = Typeface(10f, FontStyle.Bold);
				using Font itemStatus = Typeface(8.5f, FontStyle.Regular);
				graphics.FillPath(fill, outline);
				graphics.DrawPath(edge, outline);
				if (Chosen)
				{
					using var marker = new SolidBrush(ArcadeHighContrast ? GInk : GAccent);
					graphics.FillRectangle(marker, func(3), func(12), func(2), Math.Max(1, Height - func(24)));
				}
				int textWidth = Math.Max(1, Width - func(24));
				TextRenderer.DrawText(graphics, (Fav ? "★  " : "") + Text, itemTitle,
					new Rectangle(func(12), func(5), textWidth, func(20)), GInk,
					TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
				TextRenderer.DrawText(graphics, Game.system + "  ·  " + VisualState, itemStatus,
					new Rectangle(func(12), func(26), textWidth, func(17)), GFog,
					TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
				if (Focused) DrawArcadeFocus(graphics, rectangle, dpi);
				return;
			}
			if (rectangle.Height <= func(60)) return;
			int num = rectangle.Height - func(58);
			Rectangle rect = new Rectangle(rectangle.Left, rectangle.Top, rectangle.Width, num);
			int num2 = Game.id.Aggregate(17, (int h, char c) => h * 31 + c) & 0x7FFFFFFF;
			Color[] array = new Color[5]
			{
				Color.FromArgb(104, 67, 128),
				Color.FromArgb(55, 101, 103),
				Color.FromArgb(107, 70, 89),
				Color.FromArgb(59, 76, 125),
				Color.FromArgb(107, 82, 61)
			};
			Color color = array[num2 % array.Length];
			using GraphicsPath graphicsPath = RoundRect(rectangle, func(9));
			GraphicsState gstate = graphics.Save();
			graphics.SetClip(graphicsPath);
			using (SolidBrush brush = new SolidBrush(GPanel))
			{
				graphics.FillRectangle(brush, rectangle);
			}
			if (!ArcadeHighContrast)
			{
				using var brush2 = new LinearGradientBrush(rect, color, GBack, 63f);
				graphics.FillRectangle(brush2, rect);
			}
			if (Art != null)
			{
				GraphicsState gstate2 = graphics.Save();
				graphics.SetClip(rect, CombineMode.Intersect);
				using (SolidBrush brush3 = new SolidBrush(GPanel))
				{
					graphics.FillRectangle(brush3, rect);
				}
				float num3 = Math.Max((float)rect.Width / (float)Art.Width, (float)rect.Height / (float)Art.Height);
				int num4 = Math.Max(1, (int)Math.Ceiling((float)Art.Width * num3));
				int num5 = Math.Max(1, (int)Math.Ceiling((float)Art.Height * num3));
				graphics.DrawImage(Art, rect.Left + (rect.Width - num4) / 2, rect.Top + (rect.Height - num5) / 2, num4, num5);
				graphics.Restore(gstate2);
			}
			else
			{
				GraphicsState gstate3 = graphics.Save();
				graphics.SetClip(rect, CombineMode.Intersect);
				float num6 = rect.Left + rect.Width / 2f;
				float num7 = rect.Top + rect.Height * 0.45f;
				if (!ArcadeHighContrast)
				{
					using var pen = new Pen(Color.FromArgb(110, GAccent), 1f);
					for (int num8 = 0; num8 < 3; num8++)
					{
						float num9 = func(22 + num8 * 14);
						PointF[] points = new PointF[4]
						{
							new PointF(num6, num7 - num9),
							new PointF(num6 + num9, num7),
							new PointF(num6, num7 + num9),
							new PointF(num6 - num9, num7)
						};
						graphics.DrawPolygon(pen, points);
					}
				}
				if (IconArt != null)
				{
					graphics.DrawImage(IconArt, (int)num6 - func(20), (int)num7 - func(20), func(40), func(40));
				}
				else
				{
					using Font font = Typeface(28f, FontStyle.Bold);
					string initial = String.IsNullOrWhiteSpace(Text) ? "?" : StringInfo.GetNextTextElement(Text).ToUpperInvariant();
					TextRenderer.DrawText(graphics, initial, font, new Rectangle(0, (int)num7 - func(33), base.Width, func(62)), GInk, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
				using (Font font = Typeface(7f, FontStyle.Regular))
				{
					TextRenderer.DrawText(graphics, "Sin portada", font, new Rectangle(0, num - func(25), base.Width, func(20)), GFog, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
				}
				graphics.Restore(gstate3);
			}
			DrawPlatform(graphics, rect, dpi);
			using (var divider = new Pen(GEdge))
				graphics.DrawLine(divider, rect.Left, rect.Bottom, rect.Right - 1, rect.Bottom);
			if (Fav)
			{
				var badge = new Rectangle(base.Width - func(31), func(8), func(22), func(22));
				using (SolidBrush brush4 = new SolidBrush(GBack))
				{
					graphics.FillEllipse(brush4, badge);
				}
				if (ArcadeHighContrast)
				{
					using var edge = new Pen(GInk);
					graphics.DrawEllipse(edge, badge);
				}
				using Font font = Typeface(10f, FontStyle.Bold);
				TextRenderer.DrawText(graphics, "★", font, badge, GGold, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
			}
			using (Font font = Typeface(9f, FontStyle.Bold))
			{
				TextRenderer.DrawText(graphics, Text, font, new Rectangle(func(10), num + func(6), base.Width - func(20), func(29)), GInk, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
			}
			using (Font font = Typeface(8f, FontStyle.Regular))
			{
				string badgeState = availability switch
				{
					"Ruta comprobada" => "✓ Lista",
					"Arranque pendiente" => "! Por revisar",
					"No detectado en el PC" => "– Sin instalar",
					_ => VisualState
				};
				TextRenderer.DrawText(graphics, badgeState, font, new Rectangle(func(10), num + func(35), base.Width - func(20), func(18)), GFog, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			}
			graphics.Restore(gstate);
			using Pen pen2 = new Pen((Chosen || Focused) ? GAccent : (Hovered ? GFog : GEdge), (!Chosen && !Focused) ? 1 : 2);
			graphics.DrawPath(pen2, graphicsPath);
			if (Focused) DrawArcadeFocus(graphics, rectangle, dpi);
		}
	}

}
