using System.IO;
using UnityEditor;
using UnityEngine;

// Sustitución SOLO de arte: sobrescribe el archivo de imagen en su misma ruta,
// conservando nombre y .meta (GUID, pivote, tamaño de importación intactos).
// No toca código, escenas, pantallas, posiciones ni sistemas.
public static class InstalarCalidadSuperior
{
    // destino en el proyecto  <-  arte superior en ArteSuperior/
    // Auditado 19-12-2026 (ver AUDITORIA.md): solo destinos reales visibles,
    // mismo uso y aspecto. Retirados: bastion-stage-1 (era ArtTests, no jugable)
    // y RegionColour.jpg (pigmento geográfico 456x901; el arte nuevo no alinea
    // y era PNG en .jpg).
    static readonly (string destino, string arte)[] Mapa =
    {
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/FreshArt/wood.png", "i-madera.png"),
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/FreshArt/stone.png", "i-piedra.png"),
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/FreshArt/food.png", "i-comida.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/icon_heroes.png", "i-heroes.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/icon_hammer.png", "i-martillo.png"),
        // Arte a medida 19-12-2026: dimensiones exactas del destino real en main,
        // encaje sin deformar anclado abajo-centro (ArteSuperior/destinos/).
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/icon_city.png", "destinos/icon_city.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/icon_army.png", "destinos/icon_army.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/icon_world.png", "destinos/icon_world.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/icon_resources.png", "destinos/icon_resources.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/icon_task.png", "destinos/icon_task.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/icon_supplies.png", "destinos/icon_supplies.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/icon_scroll.png", "destinos/icon_scroll.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/nav_medallion.png", "destinos/nav_medallion.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/Fir.png", "destinos/Fir.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/Ruin.png", "destinos/Ruin.png"),
        ("Assets/Eldoria/World4XCanon/NearResourcePaint/Quarry.png", "destinos/Quarry.png"),
        ("Assets/Eldoria/World4XCanon/NearResourcePaint/Timber.png", "destinos/Timber.png"),
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureArt/treasure_closed_512.png", "destinos/treasure_closed_512.png"),
        // Pendientes cerrados 19-12-2026 (noche): arte ancho a medida desde el
        // original de main, misma silueta/encuadre/caja alfa que el destino.
        ("Assets/Eldoria/Resources/ValoriaModular25D/bastion_i.png", "destinos/bastion_i.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/identity_crest.png", "destinos/identity_crest.png"),
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureArt/treasure_opened_512.png", "destinos/treasure_opened_512.png"),
    };

    [MenuItem("Eldoria/Calidad Superior/Instalar arte (solo imágenes)")]
    public static void Instalar()
    {
        string raiz = Directory.GetParent(Application.dataPath).FullName;
        string arteDir = Path.Combine(raiz, "ArteSuperior");
        int n = 0;
        foreach (var (destino, arte) in Mapa)
        {
            string src = Path.Combine(arteDir, arte);
            string dst = Path.Combine(raiz, destino);
            if (!File.Exists(src) || !File.Exists(dst)) { Debug.LogWarning($"[CalidadSuperior] salto {destino}"); continue; }
            if (Path.GetExtension(src) != Path.GetExtension(dst)) { Debug.LogWarning($"[CalidadSuperior] salto por formato {destino}"); continue; }
            File.Copy(dst, dst + ".antes-calidad-superior.bak", true); // copia de seguridad
            File.Copy(src, dst, true); // mismo nombre/ruta; .meta intacto => mismo GUID
            n++;
        }
        AssetDatabase.Refresh();
        Debug.Log($"[CalidadSuperior] {n} imágenes sustituidas. Sistemas y pantallas intactos.");
    }
}
