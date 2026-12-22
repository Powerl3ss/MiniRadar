using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using MiniRadar.Core;

namespace MiniRadar.Windows;

/// <summary>Les réglages de MiniRadar : la minimap, les joueurs, ce qu'il y a autour, et l'apparence.</summary>
internal sealed class ConfigWindow(Plugin plugin) : SettingsPanel("MiniRadar", Plugin.PluginInterface, plugin.Configuration.Save)
{
    private static readonly Configuration D = new();
    private readonly Plugin plugin = plugin;
    private Configuration Cfg => plugin.Configuration;

    protected override IReadOnlyList<string> Tabs { get; } = new[] { "Minimap", "Joueurs", "Alentours", "Apparence" };
    protected override float Opacity => Cfg.SettingsOpacity;

    public override void OnClose()
    {
        base.OnClose();
        // L'aperçu et le calibrage ne doivent pas rester affichés une fois les réglages fermés.
        plugin.PreviewMode = false;
        plugin.CalibrationGuide = false;
    }

    protected override void DrawTab(int index)
    {
        switch (index)
        {
            case 0: Map(); break;
            case 1: Players(); break;
            case 2: Around(); break;
            default: Look(); break;
        }
    }

    // ------------------------------------------------------------------ Minimap

    private void Map()
    {
        Group("Minimap", Cfg.RadarVisible ? "points affichés" : "points masqués");
        Toggle("Afficher les points", "Les joueurs autour de soi, sur la minimap. Aussi avec /radar.", Cfg.RadarVisible, D.RadarVisible, v => Cfg.RadarVisible = v);
        if (plugin.HiddenReason is { } reason) Note(reason);
        Choice("Forme de la minimap", "Carrée si un autre plugin a changé sa forme : les joueurs au loin se placent alors sur le bord du carré.",
               new[] { "Ronde", "Carrée" }, (int)Cfg.MapShape, (int)D.MapShape, v => Cfg.MapShape = (MinimapShape)v);

        Group("Portée");
        Slider("Distance maximale", "En yalms : les joueurs plus loin ne sont pas affichés. À 0, tous ceux que le jeu connaît.", Cfg.MaxDistance, D.MaxDistance,
               0f, 150f, 1f, " y", v => Cfg.MaxDistance = (int)MathF.Round(v), text: v => v < 0.5f ? "sans limite" : $"{v:0} y");
        Choice("Joueurs hors de la minimap", "Sur le bord, ils montrent la direction. Masqués, seuls ceux de la carte restent.",
               new[] { "Sur le bord", "Masqués" }, (int)Cfg.Edge, (int)D.Edge, v => Cfg.Edge = (EdgeBehavior)v);
        Percent("Opacité sur le bord", "Pour distinguer les joueurs au loin de ceux qui sont vraiment sur la carte.", Cfg.EdgeOpacity, D.EdgeOpacity,
                10f, 100f, v => Cfg.EdgeOpacity = v, Cfg.Edge == EdgeBehavior.KeepOnEdge);

        Group("Grande carte");
        Toggle("Afficher aussi sur la grande carte", "Quand elle montre la zone où se trouve le personnage. Rien n'apparaît sur une autre zone.",
               Cfg.ShowOnAreaMap, D.ShowOnAreaMap, v => Cfg.ShowOnAreaMap = v);

        Group("Visibilité");
        Several("Masquer quand", "Les points disparaissent aussi en JcJ, pendant les cinématiques et quand la carte est masquée.",
                ("En combat", Cfg.HideInCombat, D.HideInCombat, v => Cfg.HideInCombat = v),
                ("En instance", Cfg.HideInDuty, D.HideInDuty, v => Cfg.HideInDuty = v));

        Group("Calibrage");
        Toggle("Repère sur la minimap", "Une croix au centre et une ligne sur le bord de la carte. S'arrête à la fermeture des réglages.",
               plugin.CalibrationGuide, v => plugin.CalibrationGuide = v);
        const string only = "Seulement si les points sont décalés. Pour vérifier : le point d'un membre du groupe doit tomber sur l'icône du jeu.";
        Slider("Décalage horizontal", only, Cfg.CalibrationX, D.CalibrationX, -20f, 20f, 0.1f, "", v => Cfg.CalibrationX = v);
        Slider("Décalage vertical", only, Cfg.CalibrationY, D.CalibrationY, -20f, 20f, 0.1f, "", v => Cfg.CalibrationY = v);
        if (Cfg.MapShape == MinimapShape.Square)
            Slider("Taille du carré", "La moitié du côté. À 0, la taille est lue dans le jeu.", Cfg.SquareHalfSize, D.SquareHalfSize, 0f, 150f, 0.5f, "",
                   v => Cfg.SquareHalfSize = v, text: v => v > 0f ? $"{v:0.#}" : $"auto ({plugin.EdgeSize(plugin.Minimap):0})");
        else
            Slider("Rayon du bord", "La distance entre le centre et le bord de la minimap ronde.", Cfg.EdgeRadius, D.EdgeRadius, 40f, 110f, 0.5f, "", v => Cfg.EdgeRadius = v);
    }

    // ------------------------------------------------------------------ Joueurs

    private static readonly string[] Shapes = { "Rond", "Losange", "Carré", "Triangle" };

    private void Players()
    {
        Group("Aperçu");
        PreviewRow();
        Category("Amis", RadarCategory.Friend, "Les joueurs de la liste d'amis. Un ami de la compagnie reste un ami.");
        Category("Compagnie", RadarCategory.FreeCompany, "Même sigle de compagnie et même monde d'origine que le personnage.");
        Category("Autres joueurs", RadarCategory.Others, "Tous les autres joueurs que le jeu connaît autour du personnage.");
        Category("Groupe", RadarCategory.Party, "Désactivé au départ : le jeu les affiche déjà sur la minimap.");
        Category("Alliance", RadarCategory.Alliance, "Désactivé au départ : le jeu les affiche déjà sur la minimap.");
    }

    private void PreviewRow() =>
        Toggle("Aperçu avec de faux joueurs", "Pour régler les couleurs sans personne autour. S'arrête à la fermeture des réglages.",
               plugin.PreviewMode, v => plugin.PreviewMode = v);

    private void Category(string title, RadarCategory category, string help)
    {
        var style = Cfg.Style(category);
        var d = D.Style(category);
        Group(title, style.Enabled ? "affichés" : "masqués");
        Toggle("Afficher", help, style.Enabled, d.Enabled, v => style.Enabled = v);
        // Masquée, une catégorie se réduit à sa première ligne ; ses réglages modifiés restent comptés.
        if (Drawing && !style.Enabled) return;
        Color("Couleur", "La couleur et la transparence du point.", style.Color, d.Color, true, v => style.Color = v);
        Slider("Taille", "Le rayon du point, en pixels.", style.Size, d.Size, 1f, 8f, 0.1f, " px", v => style.Size = v);
        Choice("Forme", "Pour reconnaître une catégorie sans se fier à la couleur.", Shapes, (int)style.Shape, (int)d.Shape, v => style.Shape = (DotShape)v);
        Toggle("Contour sombre", "Garde le point visible sur les zones claires de la carte.", style.Outline, d.Outline, v => style.Outline = v);
        Toggle("Nom à côté du point", "À réserver aux catégories peu nombreuses.", style.ShowName, d.ShowName, v => style.ShowName = v);
    }

    // ------------------------------------------------------------------ Alentours

    private void Around()
    {
        if (!Drawing) return;
        var scanner = plugin.Scanner;
        var total = scanner.TotalDetected;
        Group("Joueurs détectés", total == 0 ? "personne" : total == 1 ? "1 joueur" : $"{total} joueurs");
        Population("Amis", RadarCategory.Friend);
        Population("Compagnie", RadarCategory.FreeCompany);
        Population("Groupe", RadarCategory.Party);
        Population("Alliance", RadarCategory.Alliance);
        Population("Autres joueurs", RadarCategory.Others);
        RadarCard();

        Group("Amis et compagnie");
        const int most = 14;
        var shown = 0;
        var known = 0;
        foreach (var player in plugin.KnownPlayers())
        {
            if (++known > most) continue;
            shown++;
            var world = plugin.WorldName(player.HomeWorld);
            ImGui.PushID(known);
            if (Begin(player.Name, detail: world))
            {
                var (top, bottom) = RowSpan;
                var style = Cfg.Style(player.Category);
                MinimapOverlay.DrawShape(ImGui.GetWindowDrawList(), style.Shape, new Vector2(ImGui.GetWindowPos().X + Gutter / 2f, (top + bottom) / 2f),
                                         4f * S, Col(style.Color with { W = 1f }), 0u, 1f);
                Trail($"{player.Distance:0} y");
                End();
            }
            ImGui.PopID();
        }
        if (known == 0) Note("Aucun ami ni membre de la compagnie autour pour le moment.");
        else if (known > shown) Note($"Et {known - shown} de plus.");
    }

    private void Population(string label, RadarCategory category) =>
        Info(label, Cfg.Style(category).Enabled ? plugin.Scanner.Count(category).ToString() : $"{plugin.Scanner.Count(category)}, masqués");

    /// <summary>La même chose que la minimap, en plus grand : le nord en haut, le personnage au centre.</summary>
    private void RadarCard()
    {
        if (!Block(P(272f), out var min, out var width)) return;
        min.Y += P(17f);
        var radius = P(238f) / 2f;
        var center = min + new Vector2(width / 2f, radius);
        var drawList = ImGui.GetWindowDrawList();

        var players = plugin.DisplayedPlayers;
        var farthest = 0f;
        foreach (var player in players)
            farthest = Math.Max(farthest, player.Distance);
        var range = Math.Clamp(farthest * 1.1f, 30f, 150f);

        var corner = new Vector2(radius, radius);
        if (Cfg.MapShape == MinimapShape.Square)
        {
            drawList.AddRectFilled(center - corner, center + corner, Col(new Vector4(0f, 0f, 0f, 0.25f)));
            drawList.AddRect(center - corner, center + corner, Col(Tip.Graphite with { W = 0.45f }), 0f, ImDrawFlags.None, 1.5f * S);
            drawList.AddRect(center - corner / 2f, center + corner / 2f, Col(Tip.Rule));
        }
        else
        {
            drawList.AddCircleFilled(center, radius, Col(new Vector4(0f, 0f, 0f, 0.25f)), 64);
            drawList.AddCircle(center, radius, Col(Tip.Graphite with { W = 0.45f }), 64, 1.5f * S);
            drawList.AddCircle(center, radius / 2f, Col(Tip.Rule), 64);
        }

        drawList.AddLine(center - new Vector2(radius, 0), center + new Vector2(radius, 0), Col(Tip.Rule));
        drawList.AddLine(center - new Vector2(0, radius), center + new Vector2(0, radius), Col(Tip.Rule));

        var north = "N";
        drawList.AddText(center + new Vector2(-ImGui.CalcTextSize(north).X / 2f, -radius + 4f * S), Col(Tip.Graphite), north);
        var legend = $"{range:0} yalms";
        drawList.AddText(new Vector2(center.X + radius - ImGui.CalcTextSize(legend).X, min.Y + radius * 2f - ImGui.GetTextLineHeight()), Col(Tip.Graphite), legend);

        var geometry = new MinimapGeometry(center, radius / range, 0f, radius - 4f * S, Cfg.MapShape);
        var self = plugin.Scanner.SelfPosition;
        foreach (var rank in Enumerable.Range(0, PlayerClassifier.CategoryCount))
        {
            var style = Cfg.Style((RadarCategory)rank);
            foreach (var player in players)
            {
                if ((int)player.Category != rank)
                    continue;
                var point = MinimapProjection.Project(geometry, self, player.Position, clampToEdge: true);
                MinimapOverlay.DrawShape(drawList, style.Shape, point.Position, style.Size * 1.3f * S, Col(style.Color), style.Outline ? Col(new Vector4(0f, 0f, 0f, 0.8f)) : 0u, 1f);
            }
        }

        drawList.AddCircleFilled(center, 3.5f * S, Col(Tip.Mist), 16);
    }


    // ------------------------------------------------------------------ Apparence

    private void Look()
    {
        Group("Points");
        PreviewRow();
        Percent("Opacité des points", "Pour tous les joueurs, en plus de la transparence de leur couleur.", Cfg.Opacity, D.Opacity, 10f, 100f, v => Cfg.Opacity = v);
        Toggle("Suivre la taille de la minimap", "Les points grandissent avec la minimap agrandie dans la disposition de l'interface.",
               Cfg.ScaleWithMinimap, D.ScaleWithMinimap, v => Cfg.ScaleWithMinimap = v);
        Slider("Taille sur la grande carte", "Par rapport à la minimap.", Cfg.AreaMapDotScale, D.AreaMapDotScale, 0.5f, 3f, 0.1f, " x",
               v => Cfg.AreaMapDotScale = v, Cfg.ShowOnAreaMap);
        Toggle("Infobulle au survol", "Le nom et la distance du joueur sous la souris.", Cfg.ShowTooltips, D.ShowTooltips, v => Cfg.ShowTooltips = v);
        Group("Fenêtre de réglages");
        Percent("Opacité de la fenêtre", "À 0, seul le contenu de cette fenêtre reste visible.", Cfg.SettingsOpacity, D.SettingsOpacity, 0f, 100f, v => Cfg.SettingsOpacity = v);
    }
}
