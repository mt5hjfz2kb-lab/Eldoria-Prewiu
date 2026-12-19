using System.IO;
using UnityEditor;
using UnityEngine;

// Sustitución SOLO de arte: sobrescribe el archivo de imagen en su misma ruta,
// conservando nombre y .meta (GUID, pivote, tamaño de importación intactos).
// No toca código, escenas, pantallas, posiciones ni sistemas.
public static class InstalarCalidadSuperior
{
    // destino en el proyecto  <-  arte superior en ArteSuperior/
    static readonly (string destino, string arte)[] Mapa =
    {
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/RegionColour.jpg", "mundo-region1.png"),
        ("Assets/Eldoria/ArtTests/LayeredValoria/bastion-stage-1.png", "bastion.png"),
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
            File.Copy(dst, dst + ".antes-calidad-superior.bak", true); // copia de seguridad
            File.Copy(src, dst, true); // mismo nombre/ruta; .meta intacto => mismo GUID
            n++;
        }
        AssetDatabase.Refresh();
        Debug.Log($"[CalidadSuperior] {n} imágenes sustituidas. Sistemas y pantallas intactos.");
    }
}
