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
        // Tercera tanda (20-12-2026, solo local, sin subir): fondos de
        // Héroes, Correo y Vigilantes verificados en código de main.
        // Héroes: salón (illustrated-v2, JPEG 1600x900) y perfiles/fallback
        // (clean-v1, PNG 1536x1024), HeroesApprovedDestination.cs:641-643.
        ("Assets/Eldoria/Resources/EldoriaV41/heroes-hall-illustrated-v2.jpg", "destinos/heroes-hall-illustrated-v2.jpg"),
        ("Assets/Eldoria/Resources/EldoriaV41/heroes-hall-clean-v1.png", "destinos/heroes-hall-clean-v1.png"),
        // Correo: carta sellada del buzón vacío (PNG RGBA 1536x1024),
        // BreachWatchMailboxEmptyArtwork.cs:14. El fondo del buzón es
        // activity_panel_wide (compartido) y no entra en esta tanda.
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/MailboxArtwork/sealed_letter.png", "destinos/sealed_letter.png"),
        // Vigilantes: lo visible es DepthB11 (clean_backdrop + 6 planos de
        // parallax) sobre el cuadro painterly-v2 que los activa por nombre
        // y tamaño (RoyalGoldV3EarlyRetentionScreens.cs:448-458,
        // RoyalGoldV3VigilantsParallax.cs:131-142). Sustituir solo el cuadro
        // no cambiaría lo que se ve: van los 8 archivos, derivados del
        // mismo cuadro nuevo con los DepthUv y el alfa originales.
        ("Assets/Eldoria/Resources/EldoriaRetention/vigilants-painterly-v2.png", "destinos/vigilants-painterly-v2.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/DepthB11/clean_backdrop.png", "destinos/DepthB11/clean_backdrop.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/DepthB11/left_castle.png", "destinos/DepthB11/left_castle.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/DepthB11/bridge.png", "destinos/DepthB11/bridge.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/DepthB11/right_castle.png", "destinos/DepthB11/right_castle.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/DepthB11/left_rock.png", "destinos/DepthB11/left_rock.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/DepthB11/right_cliff.png", "destinos/DepthB11/right_cliff.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/DepthB11/near_cliff.png", "destinos/DepthB11/near_cliff.png"),
        // Cuarta tanda (20-12-2026, local): cobertura pantallas Bastión I-V.
        // Reinterpretación Ocaso desde el original de main, misma silueta,
        // alfa, encuadre y tamaño exacto; violeta de Brecha/corrupción intacto.
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/activity_panel_wide.png", "destinos/activity_panel_wide.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/action_arcane.png", "destinos/action_arcane.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/panel_obsidian.png", "destinos/panel_obsidian.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/top_velvet_ribbon.png", "destinos/top_velvet_ribbon.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/portrait_ring.png", "destinos/portrait_ring.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/wallet_inset.png", "destinos/wallet_inset.png"),
        ("Assets/Eldoria/Resources/EldoriaV41/training-landscape.png", "destinos/training-landscape.png"),
        ("Assets/Eldoria/Resources/EldoriaV41/march-scenery.png", "destinos/march-scenery.png"),
        ("Assets/Eldoria/Resources/EldoriaV41/mail-battle.png", "destinos/mail-battle.png"),
        ("Assets/Eldoria/Resources/EldoriaV41/mail-march.png", "destinos/mail-march.png"),
        ("Assets/Eldoria/Resources/EldoriaV41/mail-narrative.png", "destinos/mail-narrative.png"),
        ("Assets/Eldoria/Resources/EldoriaV41/mail-reward.png", "destinos/mail-reward.png"),
        ("Assets/Eldoria/Resources/EldoriaV41/mail-system.png", "destinos/mail-system.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/Bridge.png", "destinos/Bridge.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/Camp.png", "destinos/Camp.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/Crag.png", "destinos/Crag.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/Ridge.png", "destinos/Ridge.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/AshStalker.png", "destinos/AshStalker.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/Wolf.png", "destinos/Wolf.png"),
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureArt/resource_wood.png", "destinos/resource_wood.png"),
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureArt/resource_stone.png", "destinos/resource_stone.png"),
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureArt/resource_food.png", "destinos/resource_food.png"),
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureArt/resource_hourglass.png", "destinos/resource_hourglass.png"),
        // Quinta tanda (21-12-2026, solo local, sin subir): ceremonias/hitos
        // de Tesoros diarios + emblemas scout/Vigilantes, verificados en
        // código de main (DailyTreasurePanel.cs, RoyalGoldV3EarlyRetentionScreens.cs).
        // Misma silueta, alfa, encuadre y tamaño exacto; centros de texto vacíos.
        // Fuera: bastion_stage (nunca se carga), lyra_stage y
        // canonical_lyra_bust (ocultos/fallback tras la ilustración canónica)
        // y packs Issue186 (runtime real, pero originales no disponibles en
        // local sin red: sin tamaño/alfa exactos no se inventan destinos).
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureCeremonies/explorers_stage.png", "destinos/ceremonias/explorers_stage.png"),
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureCeremonies/vigilants_stage.png", "destinos/ceremonias/vigilants_stage.png"),
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureCeremonies/shared_ornament.png", "destinos/ceremonias/shared_ornament.png"),
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureCeremonies/canonical_lyra_illustration.png", "destinos/ceremonias/canonical_lyra_illustration.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/scouts-crest.png", "destinos/scouts-crest.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/vigilants-compass.png", "destinos/vigilants-compass.png"),
        // Sexta tanda (21-12-2026, solo local, sin subir): superficies
        // BreachWatch/HUD/Tesoros verificadas en código de main con
        // original en el clon local. Misma silueta, alfa (idéntico),
        // encuadre y tamaño exacto; centros de texto en vivo vacíos.
        // Militar: MilitaryFrameImage.cs:11,31-38 carga
        // VigiliaArt/ExperimentalMilitary/{primary,secondary}_
        // {plain,etched,ornate} según tamaño; lo instancian los botones
        // de RoyalGoldV3ManagementScreens.cs (Button/Frame/TrainingPaper).
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/ExperimentalMilitary/primary_plain.png", "destinos/militar/primary_plain.png"),
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/ExperimentalMilitary/primary_etched.png", "destinos/militar/primary_etched.png"),
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/ExperimentalMilitary/primary_ornate.png", "destinos/militar/primary_ornate.png"),
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/ExperimentalMilitary/secondary_plain.png", "destinos/militar/secondary_plain.png"),
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/ExperimentalMilitary/secondary_etched.png", "destinos/militar/secondary_etched.png"),
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/ExperimentalMilitary/secondary_ornate.png", "destinos/militar/secondary_ornate.png"),
        // Marco ceremonia Tesoros: DailyTreasurePanel.cs:498-499 lo carga
        // y :620-625/:2004-2034 lo pinta como perímetro/placa de
        // ceremonia (9-slice borde 46). card/button NO: ApplyAuthoredFrame
        // pone sprite=null (:369-377), no se pintan.
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureArt/valoria_frame_main_512.png", "destinos/valoria_frame_main_512.png"),
        // Reloj Tesoros: LoadUnifiedResourceEmblem (:331-357) pinta
        // resource_hourglass_clean_256; el resource_hourglass de v4 es
        // fallback tras él. wood/stone/food _clean_256 son fallback tras
        // FreshArt: fuera.
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureArt/resource_hourglass_clean_256.png", "destinos/resource_hourglass_clean_256.png"),
        // Retrato Aldric diálogo: prefab RoyalGoldHUD/ModalWindow ->
        // RoyalNarrativePresentation.cs:72,109-110; V4 lo reutiliza
        // (RoyalGoldV4DialogueArt.cs:384-386) antes que aldric_neutral.
        ("Assets/Eldoria/UI/ValoriaRoyalHUDV1/Sprites/Recovered/AldricPortraitOriginal.jpg", "destinos/AldricPortraitOriginal.jpg"),
        // Retratos heroes v9 (21-12-2026, solo local): SOLO retratos.
        // Aldric dialogo: RoyalGoldV3CinematicFinish.cs:38-41 carga las 4
        // variantes; neutral es la pintada por defecto (mood 0, sin llamador
        // de SetAldricPortraitMood en main: firme/preocupado/sereno quedan
        // listas con expresion distinta, no la misma cara). 512x512, alfa
        // identico entre las 4. aldric-face SALE del mapa: sin referencia
        // runtime localizada en codigo de main (v8 lo conto sin evidencia).
        ("Assets/Eldoria/Resources/UI/AldricDialogue/aldric_neutral.png", "destinos/retratos/aldric_neutral.png"),
        ("Assets/Eldoria/Resources/UI/AldricDialogue/aldric_firme.png", "destinos/retratos/aldric_firme.png"),
        ("Assets/Eldoria/Resources/UI/AldricDialogue/aldric_preocupado.png", "destinos/retratos/aldric_preocupado.png"),
        ("Assets/Eldoria/Resources/UI/AldricDialogue/aldric_sereno.png", "destinos/retratos/aldric_sereno.png"),
        // Aldric tarjeta Heroes/marcha: RoyalGoldV41SourceArt.cs:15
        // HeroPortrait("aldric") -> aldric_guardian.jpg 576x768.
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/aldric_guardian.jpg", "destinos/retratos/aldric_guardian.jpg"),
        // Aldric avatar HUD: BreachWatchHud.cs:1877 aldric_avatar 128x128.
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/UmbralII/aldric_avatar.png", "destinos/retratos/aldric_avatar.png"),
        // Lyra: el retrato pintado en Heroes es el recorte de busto de la
        // canonica de ceremonias (BreachWatchHeroesBridge.cs:88-91; la de
        // BreachWatch/Heroes es fallback byte-identica y NO entra). Ya
        // estaba en el mapa desde v5 (ceremonias/canonical_lyra_illustration,
        // 1086x1448 cuerpo entero, alfa original exacto): v9 la mejora.
        // Teatro v7 NO va: heroes-hall vuelve a los fondos v6 aprobados.
        // v12 Vigilantes estilizado (21-12-2026, solo local, sin subir):
        // mismo estilo v11 aprobado. Verificado en codigo de main
        // (RoyalGoldV3EarlyRetentionScreens.cs): engendro-reference-v3
        // etapa 15 (:542,1604; engendro-portrait es solo fallback si
        // falta aquella y NO entra), guardianes coraza/umbral/centinela/
        // vigia etapas 5/10/20/25 (:604-607,1605-1608), patrulla corrupta
        // en etapas no guardian (:603,1609) y guardian-banner-v4 sobre el
        // guardian actual (:475,1680, recorte UV :501 conservado).
        // Tamano exacto y caja alfa/anclaje del original; silueta nueva
        // del dibujo estilizado. Violeta Brecha y carmesi enemigo intactos.
        ("Assets/Eldoria/Resources/EldoriaRetention/engendro-reference-v3.png", "destinos/vigilantes/engendro-reference-v3.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/vigilant-guardian-coraza-v5.png", "destinos/vigilantes/vigilant-guardian-coraza-v5.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/vigilant-guardian-umbral-v5.png", "destinos/vigilantes/vigilant-guardian-umbral-v5.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/vigilant-guardian-centinela-v5.png", "destinos/vigilantes/vigilant-guardian-centinela-v5.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/vigilant-guardian-vigia-v5.png", "destinos/vigilantes/vigilant-guardian-vigia-v5.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/vigilant-corrupt-patrol.png", "destinos/vigilantes/vigilant-corrupt-patrol.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/guardian-banner-v4.png", "destinos/vigilantes/guardian-banner-v4.png"),
        // v14 (21-12-2026, local, sin subir): cierre 100% visible real.
        // Ledgers ciudad+mundo (77) y pantallas (33) solapan en 8 destinos
        // (arquera, arquera_veterana, guante_guia, informes_encuentros,
        // patio_de_instruccion, world_rune, slate_resource, burgundy_action):
        // 77+33-8=102 unicos nuevos; 83+102=185/185 visibles reales unicos.
        // Solapes: arquera/veterana de la tanda ciudad (alfa original
        // exacto; la de pantallas estrenaba silueta mas estrecha), los
        // otros 6 de pantallas (grado Ocaso documentado, alfa exacto).
        // Validado contra main bfba7e5: destino+.meta 102/102, tamano y
        // formato exactos 102/102, alfa exacto o sin-alfa como el original
        // 102/102. Bastion II-V y bastion_i_hd SI estan en main
        // (ArtTests/.../ValoriaCityPaint, runtime de produccion pese a la
        // carpeta; GUID de RegionOnePaintLibrary). Mundo: RegionColour,
        // NearFeatures, CoronaFaultPigment y MarginAtlas solo regrado
        // puntual alineado con alfa exacto (geografia intacta; verificar
        // Brecha/rio en Unity). HeroesApprovedMaster: atlas con UV/recortes
        // intactos. Issue186: tras instalar, actualizar sha256/bytes de
        // issue186_manifest.json (valores en VALIDACION-v14.txt) o la
        // auditoria editor Issue186ArtAudit fallara (no rompe el juego).
        // -- v14 Ciudad (52: distritos, ValoriaCityPaint Bastion I-V, arquera/veterana) --
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/ActorAtlas.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/ActorAtlas.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/ArmeriaDelPatio.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/ArmeriaDelPatio.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/BastionV/AceraZapateros.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/BastionV/AceraZapateros.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/BastionV/ArmeriaDelPatio.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/BastionV/ArmeriaDelPatio.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/BastionV/CorteCaliza.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/BastionV/CorteCaliza.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CalleDelPostigo.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CalleDelPostigo.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CarroMadera.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CarroMadera.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CasaDelGremio.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CasaDelGremio.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CasasDeOficio.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CasasDeOficio.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CasasDelCamino.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CasasDelCamino.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CasasDelPeso.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/CasasDelPeso.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/FrenteTejedores.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/FrenteTejedores.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/HuertosValoria.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/HuertosValoria.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/IdleAtlas.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/IdleAtlas.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/LindeDelVergel.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/LindeDelVergel.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/LonjaGrano.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/LonjaGrano.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/ManzanaDelAdarve.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/ManzanaDelAdarve.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/MatojosFlores.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/MatojosFlores.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/MuroDerruido.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/MuroDerruido.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/PortalesDeOficios.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/PortalesDeOficios.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/PozoPiedra.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/PozoPiedra.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/PuestoDeAbastos.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/PuestoDeAbastos.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/ToneleriaDelPostigo.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/ToneleriaDelPostigo.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/VallaLenador.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/VallaLenador.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/ViviendaDelPostigo.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/ValoriaCityDistricts/ViviendaDelPostigo.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/BastionMeadow.jpg", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/BastionMeadow.jpg"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/DistrictPaving.jpg", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/DistrictPaving.jpg"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/HaulersEarth.jpg", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/HaulersEarth.jpg"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/OrganicCobbleRoad.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/OrganicCobbleRoad.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/barracks.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/barracks.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bastion_2.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bastion_2.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bastion_3.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bastion_3.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bastion_4.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bastion_4.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bastion_5.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bastion_5.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bastion_i_hd.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bastion_i_hd.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bush_0.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bush_0.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bush_1.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bush_1.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bush_2.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/bush_2.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/granary.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/granary.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/pine_0.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/pine_0.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/pine_1.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/pine_1.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/pine_2.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/pine_2.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/ruin_arch_0.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/ruin_arch_0.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/ruin_arch_1.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/ruin_arch_1.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/sawmill_i_hd.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/sawmill_i_hd.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/sawmill_under_construction.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/sawmill_under_construction.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/stone.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/stone.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/stoneworks.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/stoneworks.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/tuft_0.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/tuft_0.png"),
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/tuft_1.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/tuft_1.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/arquera.png", "destinos/v14/Resources/ValoriaModular25D/UI/CoronaBrecha/arquera.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/arquera_veterana.png", "destinos/v14/Resources/ValoriaModular25D/UI/CoronaBrecha/arquera_veterana.png"),
        // -- v14 Mundo (19: criaturas/nodos, suelo y pigmento alineado) --
        ("Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Resources/BastionIII/ValoriaAshStalkerCoat.png", "destinos/v14/ArtTests/ValoriaReferenceClean/Integration/Resources/BastionIII/ValoriaAshStalkerCoat.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/OrganicMeadowTile.png", "destinos/v14/Resources/ValoriaModular25D/OrganicMeadowTile.png"),
        ("Assets/Eldoria/World4XCanon/CreaturePaint/Boar.png", "destinos/v14/World4XCanon/CreaturePaint/Boar.png"),
        ("Assets/Eldoria/World4XCanon/CreaturePaint/Spawn.png", "destinos/v14/World4XCanon/CreaturePaint/Spawn.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Blender/RegionOneGrassDetail.png", "destinos/v14/World4XCanon/Resources/World4X/Blender/RegionOneGrassDetail.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/CoronaFaultPigment.png", "destinos/v14/World4XCanon/Resources/World4X/CoronaFaultPigment.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/MarginAtlas.png", "destinos/v14/World4XCanon/Resources/World4X/Illustrated/MarginAtlas.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/NearFeatures.png", "destinos/v14/World4XCanon/Resources/World4X/Illustrated/NearFeatures.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/RegionColour.jpg", "destinos/v14/World4XCanon/Resources/World4X/Illustrated/RegionColour.jpg"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/ValoriaChapterFault.png", "destinos/v14/World4XCanon/Resources/World4X/ValoriaChapterFault.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/ValoriaChapterSealedFault.png", "destinos/v14/World4XCanon/Resources/World4X/ValoriaChapterSealedFault.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/ValoriaHunterCache.png", "destinos/v14/World4XCanon/Resources/World4X/ValoriaHunterCache.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/ValoriaRegionArbolAntiguo.png", "destinos/v14/World4XCanon/Resources/World4X/ValoriaRegionArbolAntiguo.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/ValoriaRegionArboledaAntigua.png", "destinos/v14/World4XCanon/Resources/World4X/ValoriaRegionArboledaAntigua.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/ValoriaRegionEarth.jpg", "destinos/v14/World4XCanon/Resources/World4X/ValoriaRegionEarth.jpg"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/ValoriaRegionGrass.jpg", "destinos/v14/World4XCanon/Resources/World4X/ValoriaRegionGrass.jpg"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/ValoriaRegionGrove.png", "destinos/v14/World4XCanon/Resources/World4X/ValoriaRegionGrove.png"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/ValoriaRegionSlate.jpg", "destinos/v14/World4XCanon/Resources/World4X/ValoriaRegionSlate.jpg"),
        ("Assets/Eldoria/World4XCanon/Resources/World4X/ValoriaRegionWater.jpg", "destinos/v14/World4XCanon/Resources/World4X/ValoriaRegionWater.jpg"),
        // -- v14 Pantallas (31: atlas heroes, correo, Tesoros, packs Issue186, scout, tutorial) --
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/PremiumSurfaces/burgundy_action.png", "destinos/v14/BreachWatch/Resources/VigiliaArt/PremiumSurfaces/burgundy_action.png"),
        ("Assets/Eldoria/BreachWatch/Resources/VigiliaArt/PremiumSurfaces/slate_resource.png", "destinos/v14/BreachWatch/Resources/VigiliaArt/PremiumSurfaces/slate_resource.png"),
        ("Assets/Eldoria/DailyTreasures/Resources/DailyTreasureCeremonies/bastion_stage.png", "destinos/v14/DailyTreasures/Resources/DailyTreasureCeremonies/bastion_stage.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/badge_claimable.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/badge_claimable.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/badge_new.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/badge_new.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_food_100.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_food_100.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_food_100k.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_food_100k.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_food_10k.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_food_10k.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_food_1k.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_food_1k.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_stone_100.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_stone_100.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_stone_100k.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_stone_100k.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_stone_10k.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_stone_10k.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_stone_1k.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_stone_1k.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_wood_100.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_wood_100.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_wood_100k.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_wood_100k.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_wood_10k.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_wood_10k.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/pack_wood_1k.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/pack_wood_1k.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/tutorial_pointing_hand.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/tutorial_pointing_hand.png"),
        ("Assets/Eldoria/Issue186Art/Resources/Issue186ResourceArt/tutorial_target_halo.png", "destinos/v14/Issue186Art/Resources/Issue186ResourceArt/tutorial_target_halo.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/scout-medallions-v5.png", "destinos/v14/Resources/EldoriaRetention/scout-medallions-v5.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/scout-mission-vignettes-v4.png", "destinos/v14/Resources/EldoriaRetention/scout-mission-vignettes-v4.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/scout-parchment-v3.png", "destinos/v14/Resources/EldoriaRetention/scout-parchment-v3.png"),
        ("Assets/Eldoria/Resources/EldoriaRetention/scouts-painterly-v2.png", "destinos/v14/Resources/EldoriaRetention/scouts-painterly-v2.png"),
        ("Assets/Eldoria/Resources/EldoriaV41/HeroesApprovedMaster.png", "destinos/v14/Resources/EldoriaV41/HeroesApprovedMaster.png"),
        ("Assets/Eldoria/Resources/EldoriaV41/archer-row.png", "destinos/v14/Resources/EldoriaV41/archer-row.png"),
        ("Assets/Eldoria/Resources/EldoriaV41/mail-card.png", "destinos/v14/Resources/EldoriaV41/mail-card.png"),
        ("Assets/Eldoria/Resources/EldoriaV41/unread-dot.png", "destinos/v14/Resources/EldoriaV41/unread-dot.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/guante_guia.png", "destinos/v14/Resources/ValoriaModular25D/UI/CoronaBrecha/guante_guia.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/informes_encuentros.png", "destinos/v14/Resources/ValoriaModular25D/UI/CoronaBrecha/informes_encuentros.png"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/patio_de_instruccion.jpg", "destinos/v14/Resources/ValoriaModular25D/UI/CoronaBrecha/patio_de_instruccion.jpg"),
        ("Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha/world_rune.png", "destinos/v14/Resources/ValoriaModular25D/UI/CoronaBrecha/world_rune.png"),
    };

    [MenuItem("Eldoria/Calidad Superior/1 Validar (no cambia nada)")]
    public static void Validar() => Ejecutar(false);

    [MenuItem("Eldoria/Calidad Superior/2 Instalar arte (solo imágenes)")]
    public static void Instalar() => Ejecutar(true);

    [MenuItem("Eldoria/Calidad Superior/3 Restaurar originales")]
    public static void Restaurar()
    {
        string raiz = Directory.GetParent(Application.dataPath).FullName;
        int n = 0, faltan = 0;
        foreach (var (destino, arte) in Mapa)
        {
            string dst = Path.Combine(raiz, destino);
            string bak = dst + ".antes-calidad-superior.bak";
            if (!File.Exists(bak)) { faltan++; Debug.LogWarning($"[CalidadSuperior] sin copia para restaurar: {destino}"); continue; }
            File.Copy(bak, dst, true); n++;
        }
        AssetDatabase.Refresh();
        Debug.Log($"[CalidadSuperior] restauradas {n}/{Mapa.Length}; sin copia: {faltan}.");
    }

    static void Ejecutar(bool aplicar)
    {
        string raiz = Directory.GetParent(Application.dataPath).FullName;
        string arteDir = Path.Combine(raiz, "ArteSuperior");
        int ok = 0, ya = 0, errores = 0;
        var informe = new System.Text.StringBuilder();
        informe.AppendLine(aplicar ? "INSTALACIÓN" : "VALIDACIÓN (sin cambios)");
        foreach (var (destino, arte) in Mapa)
        {
            string src = Path.Combine(arteDir, arte);
            string dst = Path.Combine(raiz, destino);
            string meta = dst + ".meta";
            string problema = null;
            if (!File.Exists(src)) problema = "falta arte en paquete";
            else if (!File.Exists(dst)) problema = "destino no existe en proyecto";
            else if (!File.Exists(meta)) problema = "falta .meta del destino";
            else if (!string.Equals(Path.GetExtension(src), Path.GetExtension(dst), System.StringComparison.OrdinalIgnoreCase)) problema = "formato distinto";
            if (problema != null) { errores++; informe.AppendLine($"ERROR {destino}: {problema}"); Debug.LogError($"[CalidadSuperior] {destino}: {problema}"); continue; }
            bool igual = new FileInfo(src).Length == new FileInfo(dst).Length &&
                         System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(src), File.ReadAllBytes(dst));
            if (igual) { ya++; informe.AppendLine($"YA INSTALADO {destino}"); continue; }
            if (aplicar)
            {
                string bak = dst + ".antes-calidad-superior.bak";
                if (!File.Exists(bak)) File.Copy(dst, bak, false); // backup original solo 1ª vez: idempotente
                File.Copy(src, dst, true); // mismo nombre/ruta; .meta intacto => mismo GUID/pivote
            }
            ok++; informe.AppendLine($"{(aplicar ? "SUSTITUIDO" : "LISTO")} {destino} <- {arte}");
        }
        string rutaInforme = Path.Combine(raiz, aplicar ? "calidad-superior-instalacion.txt" : "calidad-superior-validacion.txt");
        File.WriteAllText(rutaInforme, informe.ToString());
        if (aplicar) AssetDatabase.Refresh();
        Debug.Log($"[CalidadSuperior] {(aplicar ? "sustituidas" : "listas")} {ok}, ya instaladas {ya}, errores {errores}, total {Mapa.Length}. Informe: {rutaInforme}");
        if (errores > 0) Debug.LogError("[CalidadSuperior] Hay errores: revisa el informe antes de seguir. Nada se ha fusionado ni publicado.");
    }
}
