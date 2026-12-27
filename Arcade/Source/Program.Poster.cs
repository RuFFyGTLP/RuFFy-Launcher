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

		private static Color MixPosterColor(Color from, Color to, double amount) => Color.FromArgb(
			(int)(from.R + (to.R - from.R) * amount),
			(int)(from.G + (to.G - from.G) * amount),
			(int)(from.B + (to.B - from.B) * amount));

		private bool IsReadyInstalled => String.Equals(availability, "Ruta comprobada", StringComparison.Ordinal);
		private bool IsUninstalled => String.Equals(availability, "No instalado", StringComparison.Ordinal) ||
			String.Equals(availability, "No detectado en el PC", StringComparison.Ordinal);

		private Color AvailabilityInk() => ArcadeHighContrast ? GFog : availability switch
		{
			"Ruta comprobada" => Color.FromArgb(138, 224, 174),
			"Arranque pendiente" => Color.FromArgb(242, 198, 108),
			"No instalado" or "No detectado en el PC" => Color.FromArgb(164, 158, 180),
			_ => GFog
		};

        internal const int ArtworkFooterHeight = 80;

        private void DrawPlatform(Graphics graphics, Rectangle area)
        {
            if (String.IsNullOrWhiteSpace(Game.system) || area.Width <= 0) return;
            using Font font = Typeface(7.5f, FontStyle.Bold);
            TextRenderer.DrawText(graphics, Game.system, font, area, GInk, TextFormatFlags.SingleLine |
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
				Color compactFill = !ArcadeHighContrast && (Hovered || Chosen)
					? MixPosterColor(GPanel, GAccent, Chosen ? 0.18 : 0.08)
					: GPanel;
				using SolidBrush fill = new SolidBrush(compactFill);
				using Pen edge = new Pen(Focused || Chosen ? GAccent : (Hovered && !ArcadeHighContrast ? Color.FromArgb(165, GAccent) : GEdge), Focused ? 2 : 1);
				using Font itemTitle = Typeface(10f, FontStyle.Bold);
				using Font itemStatus = Typeface(8.5f, FontStyle.Regular);
				graphics.FillPath(fill, outline);
				graphics.DrawPath(edge, outline);
				if (Chosen)
				{
					using var marker = new SolidBrush(ArcadeHighContrast ? GInk : GAccent);
					graphics.FillRectangle(marker, func(3), func(12), func(2), Math.Max(1, Height - func(24)));
				}
				int starReserve = Fav ? func(24) : 0;
				int textWidth = Math.Max(1, Width - func(24) - starReserve);
				Color titleInk = !ArcadeHighContrast && IsUninstalled ? GFog : GInk;
				TextRenderer.DrawText(graphics, Text, itemTitle,
					new Rectangle(func(12), func(5), textWidth, func(20)), titleInk,
					TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
				TextRenderer.DrawText(graphics, VisualState + "  ·  " + Game.system, itemStatus,
					new Rectangle(func(12), func(26), textWidth, func(17)), AvailabilityInk(),
					TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
				if (Fav)
				{
					var starBox = new Rectangle(Width - func(28), (Height - func(16)) / 2, func(16), func(16));
					ArcadeIcons.Draw(graphics, "star-filled", starBox, ArcadeHighContrast ? GInk : GGold);
				}
				if (Focused) DrawArcadeFocus(graphics, rectangle, dpi);
				return;
			}
			if (rectangle.Height <= func(ArtworkFooterHeight + 2)) return;
			int num = rectangle.Height - func(ArtworkFooterHeight);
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
			Color cardSurface = !ArcadeHighContrast && (Hovered || Chosen)
				? MixPosterColor(GPanel, GAccent, Chosen ? 0.14 : 0.06)
				: GPanel;
			using (SolidBrush brush = new SolidBrush(cardSurface))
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
				if (!ArcadeHighContrast && IsUninstalled)
				{
					using var dim = new SolidBrush(Color.FromArgb(115, GBack));
					graphics.FillRectangle(dim, rect);
				}
				if (!ArcadeHighContrast)
				{
					int fadeHeight = Math.Max(func(18), rect.Height / 4);
					var fadeRect = new Rectangle(rect.Left, rect.Bottom - fadeHeight, rect.Width, fadeHeight);
					using var vignette = new LinearGradientBrush(fadeRect, Color.FromArgb(0, cardSurface), Color.FromArgb(150, cardSurface), LinearGradientMode.Vertical);
					graphics.FillRectangle(vignette, fadeRect);
				}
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
					if (!IsDetectedSoftware(Game)) TextRenderer.DrawText(graphics, "Sin portada", font, new Rectangle(0, num - func(25), base.Width, func(20)), GFog, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
				}
				graphics.Restore(gstate3);
			}
            int metadataTop = rect.Bottom + func(59);
            int metadataWidth = base.Width - func(Fav ? 39 : 20);
            DrawPlatform(graphics, new Rectangle(func(10), metadataTop, metadataWidth, func(16)));
			using (var divider = new Pen(GEdge))
				graphics.DrawLine(divider, rect.Left, rect.Bottom, rect.Right - 1, rect.Bottom);
			if (Fav)
			{
                var favorite = new Rectangle(base.Width - func(29), metadataTop, func(19), func(16));
                ArcadeIcons.Draw(graphics, "star-filled", favorite, ArcadeHighContrast ? GInk : GGold);
			}
			using (Font font = Typeface(9f, FontStyle.Bold))
			{
				Color gridTitleInk = !ArcadeHighContrast && IsUninstalled ? GFog : GInk;
				TextRenderer.DrawText(graphics, Text, font, new Rectangle(func(10), num + func(6), base.Width - func(20), func(33)), gridTitleInk, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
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
				var badgeBounds = new Rectangle(func(10), num + func(40), base.Width - func(20), func(18));
				if (!ArcadeHighContrast && IsReadyInstalled)
				{
					int pillWidth = Math.Min(badgeBounds.Width, TextRenderer.MeasureText(badgeState, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + func(12));
					var pillRect = new Rectangle(badgeBounds.Left, badgeBounds.Top + func(1), pillWidth, badgeBounds.Height - func(2));
					using GraphicsPath pill = RoundRect(pillRect, func(5));
					using var pillFill = new SolidBrush(Color.FromArgb(34, 74, 54));
					using var pillBorder = new Pen(Color.FromArgb(88, 138, 224, 174));
					graphics.FillPath(pillFill, pill);
					graphics.DrawPath(pillBorder, pill);
					TextRenderer.DrawText(graphics, badgeState, font, pillRect, AvailabilityInk(), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
				else
				{
					TextRenderer.DrawText(graphics, badgeState, font, badgeBounds, AvailabilityInk(), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
			}
			graphics.Restore(gstate);
			Color borderInk = (Chosen || Focused) ? GAccent : (Hovered ? (ArcadeHighContrast ? GInk : Color.FromArgb(165, GAccent)) : GEdge);
			using Pen pen2 = new Pen(borderInk, (!Chosen && !Focused) ? 1 : 2);
			graphics.DrawPath(pen2, graphicsPath);
			if (Focused) DrawArcadeFocus(graphics, rectangle, dpi);
		}
	}

}
