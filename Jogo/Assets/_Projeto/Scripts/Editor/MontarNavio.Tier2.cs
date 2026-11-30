using System;
using System.Collections.Generic;
using Jogo.Combate;
using Jogo.Inimigos.Piratas;
using Jogo.Mundo;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Navio pirata MÉDIO (tier 2, E11 + A4 + A7 — GDD 11.4): casco curvo Kenney Pirate Kit
    /// (<c>ship-pirate-medium</c> com portinholas reais), convés e tombadilho em madeira pintada da jangada
    /// (<c>MadeiraJangada.mat</c>), 3 canhões + 2 atiradores no convés, 2 mastros com velas pretas de caveira,
    /// tombadilho na popa (y = 3,00) com 2 rampas alinhadas às escadas Kenney, 4 pontos de saque, props A7
    /// (HalloweenBits + MedievalHexagon com 1 caixão decorado de destaque) e tochas de parede fora da combinação.
    /// </summary>
    public static partial class MontarNavio
    {
        private static readonly string[] ModelosFbxTier2 =
        {
            "NavioMedio_Casco", "NavioMedio_Mastro", "NavioMedio_Vela", "NavioMedio_VelaRasgada",
            "NavioMedio_Leme", "NavioMedio_LemeQuebrado", "PirataAtirador", "PirataAtirador_Caido",
            "MosqueteFumaca", "BrilhoCano",
        };

        private const float YConves = YConvesNavio;
        private const float YTombadilho = YTombadilhoNavio;

        private static void GarantirDefinicaoTier2()
        {
            string caminho = PastaPiratas + "navio_tier2.asset";
            var def = AssetDatabase.LoadAssetAtPath<NavioPirataDefinicao>(caminho);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<NavioPirataDefinicao>();
                def.AplicarPadraoTier2();
                AssetDatabase.CreateAsset(def, caminho);
            }
            else if (def.tabelaLoot == null || def.tabelaLoot.Length == 0 || def.tier != 2)
            {
                def.AplicarPadraoTier2();
            }
            EditorUtility.SetDirty(def);
        }

        private static void MontarPrefabNavioTier2(
            Material matCasco, Material matKenney, Material matMadeiraConves, Material matKayKit,
            Material matDestaqueAbordagem, MalhasKenneyNavio malhasKenney)
        {
            var raiz = new GameObject("NavioPirata_T2");
            try
            {
                var corpo = raiz.AddComponent<CorpoFlutuante>();
                corpo.Configurar(2.9f, 8.0f, 0f);
                var soCorpo = new SerializedObject(corpo);
                soCorpo.FindProperty("intensidadeBalanco").floatValue = 0.25f;
                soCorpo.FindProperty("inclinacaoMaxima").floatValue = 4f;
                soCorpo.ApplyModifiedPropertiesWithoutUndo();
                var plataforma = raiz.AddComponent<PlataformaNavio>();
                var navio = raiz.AddComponent<NavioPirata>();

                // 1. Casco curvo em tábuas pintadas (MadeiraJangada.mat: madeira escura T2 + faixa molhada escura)
                //    + detalhes/friso vermelho/contorno popa/portinholas (NavioKenney.mat) + convés MadeiraJangada.
                if (malhasKenney.CascoMadeiraT2 != null)
                {
                    InstanciarMalhaKenneyAsset(malhasKenney.CascoMadeiraT2, raiz.transform, "CascoMadeira", matMadeiraConves,
                        Vector3.zero, Vector3.zero, Vector3.one, sombra: true);
                    if (malhasKenney.CascoDetalhesT2 != null)
                    {
                        InstanciarMalhaKenneyAsset(malhasKenney.CascoDetalhesT2, raiz.transform, "CascoDetalhes", matKenney,
                            Vector3.zero, Vector3.zero, Vector3.one, sombra: true);
                    }
                }
                else
                {
                    GameObject cascoFallback = InstanciarFbxOuPlaceholder("NavioMedio_Casco", matCasco, new Vector3(6.0f, 3.5f, 17f));
                    cascoFallback.name = "Casco";
                    cascoFallback.transform.SetParent(raiz.transform, false);
                }

                if (malhasKenney.ConvesMadeiraT2 != null)
                {
                    InstanciarMalhaKenneyAsset(malhasKenney.ConvesMadeiraT2, raiz.transform, "ConvesMadeira", matMadeiraConves,
                        Vector3.zero, Vector3.zero, Vector3.one, sombra: false);
                }

                var colisorCascoObj = new GameObject("ColisorCasco");
                colisorCascoObj.transform.SetParent(raiz.transform, false);
                var caixaCasco = colisorCascoObj.AddComponent<BoxCollider>();
                caixaCasco.center = new Vector3(0f, 0.20f, 0.15f);
                caixaCasco.size = new Vector3(5.60f, 2.60f, 14.40f);

                // 2. Plataforma: convés (y = 1,60), proa, tombadilho (y = 3,00), 2 rampas nas escadas Kenney,
                //    paredes fechando 100% do contorno sem frestas nas diagonais e 2 pontos de subida.
                var platObj = new GameObject("Plataforma");
                platObj.transform.SetParent(raiz.transform, false);
                Transform p = platObj.transform;
                BoxCollider pisoConves = CriarCaixaDesligada(p, "PisoConves", new Vector3(0f, YConves - 0.10f, 0.00f), new Vector3(4.80f, 0.20f, 5.60f));
                BoxCollider pisoProa = CriarCaixaDesligada(p, "PisoProa", new Vector3(0f, YConves - 0.10f, 4.10f), new Vector3(2.80f, 0.20f, 2.80f));
                BoxCollider pisoTombTras = CriarCaixaDesligada(p, "PisoTombadilhoTras", new Vector3(0f, YTombadilho - 0.10f, -5.75f), new Vector3(4.70f, 0.20f, 3.00f));
                BoxCollider pisoTombCentro = CriarCaixaDesligada(p, "PisoTombadilhoCentro", new Vector3(0f, YTombadilho - 0.10f, -3.60f), new Vector3(2.25f, 0.20f, 1.75f));
                BoxCollider rampaBom = CriarRampaDesligada(p, "RampaTombadilhoBombordo", new Vector3(-1.76f, 2.20f, -3.235f), 30.6f, new Vector3(1.28f, 0.20f, 2.78f));
                BoxCollider rampaEst = CriarRampaDesligada(p, "RampaTombadilhoEstibordo", new Vector3(1.76f, 2.20f, -3.235f), 30.6f, new Vector3(1.28f, 0.20f, 2.78f));

                BoxCollider[] paredes =
                {
                    CriarCaixaDesligada(p, "AmuradaEstibordo", new Vector3(2.56f, 2.40f, 0.00f), new Vector3(0.34f, 1.80f, 5.90f)),
                    CriarCaixaDesligada(p, "AmuradaBombordo", new Vector3(-2.56f, 2.40f, 0.00f), new Vector3(0.34f, 1.80f, 5.90f)),
                    CriarCaixaDesligada(p, "OmbroProaEstibordo", new Vector3(1.98f, 2.20f, 2.78f), new Vector3(1.25f, 1.40f, 0.30f)),
                    CriarCaixaDesligada(p, "OmbroProaBombordo", new Vector3(-1.98f, 2.20f, 2.78f), new Vector3(1.25f, 1.40f, 0.30f)),
                    CriarCaixaDesligada(p, "AmuradaProaEstibordo", new Vector3(1.55f, 2.25f, 4.10f), new Vector3(0.30f, 1.50f, 3.00f)),
                    CriarCaixaDesligada(p, "AmuradaProaBombordo", new Vector3(-1.55f, 2.25f, 4.10f), new Vector3(0.30f, 1.50f, 3.00f)),
                    CriarCaixaDesligada(p, "AmuradaBico", new Vector3(0f, 2.35f, 5.55f), new Vector3(3.10f, 1.60f, 0.30f)),
                    CriarCaixaDesligada(p, "ParedeCabineFrente", new Vector3(0f, 2.30f, -2.76f), new Vector3(2.30f, 1.40f, 0.26f)),
                    CriarCaixaDesligada(p, "ParapeitoTombEstibordo", new Vector3(2.50f, 2.95f, -4.60f), new Vector3(0.34f, 2.80f, 5.60f)),
                    CriarCaixaDesligada(p, "ParapeitoTombBombordo", new Vector3(-2.50f, 2.95f, -4.60f), new Vector3(0.34f, 2.80f, 5.60f)),
                    CriarCaixaDesligada(p, "ParapeitoPopa", new Vector3(0f, 3.55f, -7.32f), new Vector3(5.20f, 1.50f, 0.32f)),
                    CriarCaixaDesligada(p, "BalaustradaTombFrente", new Vector3(0f, 3.45f, -2.76f), new Vector3(2.30f, 0.90f, 0.24f)),
                    CriarCaixaDesligada(p, "MastroPrincipal", new Vector3(0f, 2.20f, -0.80f), new Vector3(0.60f, 1.20f, 0.60f)),
                    CriarCaixaDesligada(p, "MastroProa", new Vector3(0f, 2.20f, 4.20f), new Vector3(0.52f, 1.20f, 0.52f)),
                    CriarCaixaDesligada(p, "Timao", new Vector3(0f, 3.45f, -3.10f), new Vector3(0.52f, 0.90f, 0.45f)),
                };
                Transform subidaEst = CriarPonto(p, "SubidaEstibordo", new Vector3(2.88f, YConves + 0.05f, 0f), Quaternion.Euler(0f, -90f, 0f));
                Transform subidaBom = CriarPonto(p, "SubidaBombordo", new Vector3(-2.88f, YConves + 0.05f, 0f), Quaternion.Euler(0f, 90f, 0f));
                plataforma.Configurar(
                    new[] { pisoConves, pisoProa, pisoTombTras, pisoTombCentro, rampaBom, rampaEst },
                    paredes,
                    new[] { subidaEst, subidaBom });

                var renderersAbordagem = new List<Renderer>(10);
                var marcadoresAbordagem = new List<GameObject>(3);
                MontarEscada(raiz.transform, "EscadaEstibordo", matCasco, matDestaqueAbordagem, new Vector3(3.08f, 2.48f, 0f), 90f, renderersAbordagem, marcadoresAbordagem);
                MontarEscada(raiz.transform, "EscadaBombordo", matCasco, matDestaqueAbordagem, new Vector3(-3.08f, 2.48f, 0f), -90f, renderersAbordagem, marcadoresAbordagem);

                // 3. Pontos fracos na ordem canônica: [0..2] canhões nas portinholas reais, [3] mastro, [4] leme.
                PontoFracoNavio pfC0 = MontarCanhao(raiz.transform, "Canhao_EstibordoProa", 0, 1, matKenney, malhasKenney.InverterZCanhao, new Vector3(1.96f, YConves, 2.32f), 90f, out CanhaoPirata c0);
                PontoFracoNavio pfC1 = MontarCanhao(raiz.transform, "Canhao_EstibordoPopa", 1, 1, matKenney, malhasKenney.InverterZCanhao, new Vector3(1.96f, YConves, -1.45f), 90f, out CanhaoPirata c1);
                PontoFracoNavio pfC2 = MontarCanhao(raiz.transform, "Canhao_BombordoCentro", 2, -1, matKenney, malhasKenney.InverterZCanhao, new Vector3(-1.96f, YConves, 1.65f), -90f, out CanhaoPirata c2);
                PontoFracoNavio pfMastro = MontarMastrosTier2(raiz.transform, 3, matCasco, matKenney, malhasKenney,
                    out GameObject bandeiraPirata, out GameObject bandeiraBranca, out Transform velaInteira, out Transform velaRasgada);
                PontoFracoNavio pfLeme = MontarLemeTier2(raiz.transform, 4, matCasco);

                // 4. Tripulação: 2 atiradores nos postos de tiro (preservados intactos com o telégrafo M2-02).
                Material matBrilho = ObterMaterialBrilhoCano();
                Mesh malhaFaisca = ObterMalhaFaiscaCano();
                AtiradorPirata a0 = MontarAtirador(raiz.transform, "Atirador_Estibordo", matCasco, matBrilho, malhaFaisca, new Vector3(2.05f, YConves, 1.20f), 90f, 11u);
                AtiradorPirata a1 = MontarAtirador(raiz.transform, "Atirador_Tombadilho", matCasco, matBrilho, malhaFaisca, new Vector3(-1.95f, YTombadilho, -5.40f), -90f, 29u);

                // 5. Prancha e saque (baú do capitão em destaque no tombadilho + 3 containers Kenney no convés).
                PranchaAbordagem prancha = MontarPrancha(raiz.transform, matKenney, matDestaqueAbordagem, renderersAbordagem, marcadoresAbordagem);
                prancha.transform.localPosition = new Vector3(5.0f, 2.0f, 0f);
                ContainerSaqueNavio bau = MontarBau(raiz.transform, matKenney, malhasKenney, escalaVisual: 1.08f);
                bau.transform.localPosition = new Vector3(0.85f, YTombadilho, -5.55f);
                ContainerSaqueNavio caixote1 = MontarPropSaque(raiz.transform, "CaixoteNavio", "caixote", matKenney, new Vector3(1.55f, YConves, -2.30f), 18f, new Vector3(0.80f, 0.78f, 0.80f), "crate");
                ContainerSaqueNavio barril = MontarPropSaque(raiz.transform, "BarrilNavio", "barril", matKenney, new Vector3(-1.75f, YConves, -1.35f), 0f, new Vector3(0.72f, 0.84f, 0.72f), "barrel");
                ContainerSaqueNavio caixote2 = MontarPropSaque(raiz.transform, "CaixoteNavio", "caixote_proa", matKenney, new Vector3(-1.55f, YConves, 3.05f), -22f, new Vector3(0.80f, 0.78f, 0.80f), "crate-bottles");

                // 6. Acabamentos decorativos Kenney + A7 KayKit (HalloweenBits + MedievalHexagon) + tochas de parede.
                var excluirSubarvores = new List<Transform>(8)
                {
                    prancha.transform,
                    bandeiraPirata.transform,
                    bandeiraBranca.transform,
                    velaInteira,
                    velaRasgada,
                };
                MontarDecoracaoTier2(raiz.transform, matKenney, matKayKit, malhasKenney, excluirSubarvores);

                // M5-01: combina casco e peças decorativas fixas por material (mantendo pontos fracos, atiradores,
                // canhões, prancha, escadas de abordagem, containers, velas, bandeiras de rendição e tochas separados).
                CombinadorIlha.CombinarNavio(
                    raiz,
                    PastaModelosCombinados,
                    "NavioT2",
                    excluirSubarvores: excluirSubarvores,
                    excluirRenderers: renderersAbordagem);

                navio.ConfigurarPrefab(corpo, plataforma,
                    new[] { pfC0, pfC1, pfC2, pfMastro, pfLeme },
                    new[] { c0, c1, c2 },
                    new[] { bau, caixote1, barril, caixote2 },
                    prancha, bandeiraPirata, bandeiraBranca, velaInteira, velaRasgada);
                navio.ConfigurarTripulacao(new[] { a0, a1 });
                navio.ConfigurarDestaquesAbordagem(renderersAbordagem.ToArray(), marcadoresAbordagem.ToArray());

                SalvarPrefab(raiz, PastaPiratas + "NavioPirata_T2.prefab");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static PontoFracoNavio MontarMastrosTier2(
            Transform pai, int indice, Material matCasco, Material matKenney, MalhasKenneyNavio malhasKenney,
            out GameObject bandeiraPirata, out GameObject bandeiraBranca, out Transform velaInteira, out Transform velaRasgada)
        {
            var obj = new GameObject("Mastro");
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = new Vector3(0f, YConves, 0f);

            // 2 mastros Kenney com cestos de gávea (principal em z = -0,80; proa em z = +4,20) + enxárcias + flâmula de proa.
            var postes = new GameObject("Postes");
            postes.transform.SetParent(obj.transform, false);
            GameObject mastroPrincipal = InstanciarKenney(
                "mast", postes.transform, "MastroPrincipal", matKenney,
                new Vector3(0f, 0f, -0.80f), Vector3.zero, new Vector3(0.96f, 1.33f, 0.96f), sombra: true);
            if (mastroPrincipal != null)
            {
                InstanciarKenney(
                    "mast", postes.transform, "MastroProa", matKenney,
                    new Vector3(0f, 0f, 4.20f), Vector3.zero, new Vector3(0.82f, 1.07f, 0.82f), sombra: true);
                InstanciarKenneyBandeira(
                    "flag-pirate-pennant", postes.transform, "FlamulaMastroProa", matKenney,
                    alturaAlvo: 1.55f, new Vector3(0f, 7.60f, 4.20f), new Vector3(0f, 90f, 0f), sombra: false);
                if (malhasKenney.EnxarciaT2Principal != null)
                    InstanciarMalhaKenneyAsset(malhasKenney.EnxarciaT2Principal, postes.transform, "EnxarciaPrincipal", matKenney,
                        Vector3.zero, Vector3.zero, Vector3.one, sombra: false);
                if (malhasKenney.EnxarciaT2Proa != null)
                    InstanciarMalhaKenneyAsset(malhasKenney.EnxarciaT2Proa, postes.transform, "EnxarciaProa", matKenney,
                        Vector3.zero, Vector3.zero, Vector3.one, sombra: false);
            }
            else
            {
                GameObject fallbackPostes = InstanciarFbxOuPlaceholder("NavioMedio_Mastro", matCasco, new Vector3(0.5f, 9.5f, 0.5f));
                fallbackPostes.transform.SetParent(postes.transform, false);
            }

            // Tier 2: velas escuras com emblema de caveira 3D no mastro principal + vela escura com faixa pirata na proa (sólidas, sem transparência).
            var grupoInteiro = new GameObject("VelasInteiras").transform;
            grupoInteiro.SetParent(obj.transform, false);
            var grupoRasgado = new GameObject("VelasRasgadas").transform;
            grupoRasgado.SetParent(obj.transform, false);

            VelaTier2(grupoInteiro, "VelaPrincipal", malhasKenney.VelaT2PrincipalCaveira, "NavioMedio_Vela", matKenney, matCasco, new Vector3(0f, 6.90f, -0.50f), 1f);
            VelaTier2(grupoInteiro, "VelaProa", malhasKenney.VelaT2ProaEscura, "NavioMedio_Vela", matKenney, matCasco, new Vector3(0f, 5.65f, 4.45f), 0.78f);
            VelaTier2(grupoRasgado, "VelaRasgadaPrincipal", malhasKenney.VelaT2RasgadaPrincipal, "NavioMedio_VelaRasgada", matKenney, matCasco, new Vector3(0f, 6.90f, -0.50f), 1f);
            VelaTier2(grupoRasgado, "VelaRasgadaProa", malhasKenney.VelaT2RasgadaProa, "NavioMedio_VelaRasgada", matKenney, matCasco, new Vector3(0f, 5.65f, 4.45f), 0.78f);

            grupoRasgado.gameObject.SetActive(false);
            velaInteira = grupoInteiro;
            velaRasgada = grupoRasgado;

            bandeiraPirata = InstanciarFbxOuPlaceholder("BandeiraPirata", matCasco, new Vector3(0.08f, 0.90f, 1.50f), sombra: false);
            bandeiraPirata.name = "BandeiraPirata";
            bandeiraPirata.transform.SetParent(obj.transform, false);
            bandeiraPirata.transform.localPosition = new Vector3(0f, 9.75f, -0.89f);
            bandeiraBranca = InstanciarFbxOuPlaceholder("BandeiraBranca", matCasco, new Vector3(0.08f, 0.90f, 1.50f), sombra: false);
            bandeiraBranca.name = "BandeiraBranca";
            bandeiraBranca.transform.SetParent(obj.transform, false);
            bandeiraBranca.transform.localPosition = new Vector3(0f, 9.75f, -0.89f);
            bandeiraBranca.SetActive(false);

            var col = obj.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 5.0f, 1.7f);
            col.size = new Vector3(3.0f, 6.0f, 6.6f);
            var vida = obj.AddComponent<Vida>();
            ConfigurarAlvoCombate(obj, vida, new Vector3(0f, 5.0f, 1.7f), 2.0f);
            var pf = obj.AddComponent<PontoFracoNavio>();
            pf.ConfigurarPrefab(TipoPontoFraco.Mastro, indice, inteiro: null, quebrado: null, colisores: new Collider[] { col },
                desligarExtras: new[] { grupoInteiro.gameObject }, ligarExtras: new[] { grupoRasgado.gameObject });
            return pf;
        }

        private static void VelaTier2(
            Transform pai, string nomeObj, Mesh malhaAssada, string fallbackFbx,
            Material matKenney, Material matCasco, Vector3 pos, float escala)
        {
            if (malhaAssada != null)
            {
                InstanciarMalhaKenneyAsset(malhaAssada, pai, nomeObj, matKenney, pos, Vector3.zero, Vector3.one * escala, sombra: true);
                return;
            }
            GameObject vela = InstanciarFbxOuPlaceholder(fallbackFbx, matCasco, new Vector3(5.0f, 4.5f, 0.4f));
            vela.name = nomeObj;
            vela.transform.SetParent(pai, false);
            vela.transform.localPosition = pos;
            vela.transform.localScale = Vector3.one * escala;
        }

        private static PontoFracoNavio MontarLemeTier2(Transform pai, int indice, Material mat)
        {
            var obj = new GameObject("Leme");
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = new Vector3(0f, 0f, -6.95f);
            GameObject inteiro = InstanciarFbxOuPlaceholder("NavioMedio_Leme", mat, new Vector3(0.40f, 2.6f, 1.20f));
            inteiro.name = "Inteiro";
            inteiro.transform.SetParent(obj.transform, false);
            GameObject quebrado = InstanciarFbxOuPlaceholder("NavioMedio_LemeQuebrado", mat, new Vector3(0.40f, 1.5f, 0.9f));
            quebrado.name = "Quebrado";
            quebrado.transform.SetParent(obj.transform, false);
            quebrado.SetActive(false);
            var col = obj.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.85f, -0.30f);
            col.size = new Vector3(1.10f, 2.50f, 1.40f);
            var vida = obj.AddComponent<Vida>();
            ConfigurarAlvoCombate(obj, vida, new Vector3(0f, 0.85f, -0.30f), 1.2f);
            var pf = obj.AddComponent<PontoFracoNavio>();
            pf.ConfigurarPrefab(TipoPontoFraco.Leme, indice, inteiro, quebrado, new Collider[] { col });
            return pf;
        }

        private static AtiradorPirata MontarAtirador(Transform pai, string nome, Material mat, Material matBrilho, Mesh malhaFaisca, Vector3 pos, float rotY, uint semente)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = pos;
            obj.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            var corpo = new GameObject("Corpo").transform;
            corpo.SetParent(obj.transform, false);
            GameObject modelo = InstanciarFbxOuPlaceholder("PirataAtirador", mat, new Vector3(0.6f, 1.75f, 0.4f));
            modelo.name = "Modelo";
            modelo.transform.SetParent(corpo, false);
            Transform cano = BuscarFilho(modelo.transform, "Cano");
            if (cano == null) cano = CriarPonto(corpo, "Cano", new Vector3(0.165f, 1.285f, 1.115f), Quaternion.identity);

            GameObject brilho = InstanciarFbxOuPlaceholder("BrilhoCano", matBrilho, Vector3.one * 0.2f, sombra: false, esfera: true);
            brilho.name = "BrilhoAviso";
            brilho.transform.SetParent(cano, false);
            brilho.transform.localPosition = Vector3.zero;
            Renderer desenhoNucleo = brilho.GetComponentInChildren<Renderer>(true);
            if (desenhoNucleo != null)
            {
                desenhoNucleo.shadowCastingMode = ShadowCastingMode.Off;
                desenhoNucleo.receiveShadows = false;
            }

            // Estrela/faísca cruzada (M2-02) para leitura nítida do telegráfico a 40 m no celular.
            MeshRenderer desenhoFaisca = CriarCamadaMalha(brilho.transform, "FaiscaCano", malhaFaisca, matBrilho, Vector3.zero);
            brilho.SetActive(false);

            var capsula = corpo.gameObject.AddComponent<CapsuleCollider>();
            capsula.center = new Vector3(0f, 0.95f, 0f);
            capsula.height = 1.8f;
            capsula.radius = 0.35f;
            capsula.enabled = false; // ligado só exposto (AtiradorPirata)

            obj.AddComponent<Vida>();
            var atirador = obj.AddComponent<AtiradorPirata>();
            var alvo = obj.AddComponent<AlvoCombate>();
            var so = new SerializedObject(alvo);
            so.FindProperty("receptor").objectReferenceValue = atirador; // o dano passa pela regra "só exposto"
            so.FindProperty("centroLocal").vector3Value = new Vector3(0f, 1.2f, 0f);
            so.FindProperty("raioSemColisor").floatValue = 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            alvo.enabled = false;
            atirador.ConfigurarPrefab(corpo, cano, brilho.transform, capsula, alvo, semente);
            atirador.ConfigurarFaisca(desenhoFaisca.transform, desenhoNucleo, desenhoFaisca);
            return atirador;
        }

        private static Transform BuscarFilho(Transform raiz, string nome)
        {
            if (raiz.name == nome) return raiz;
            for (int i = 0; i < raiz.childCount; i++)
            {
                Transform achado = BuscarFilho(raiz.GetChild(i), nome);
                if (achado != null) return achado;
            }
            return null;
        }

        private static Mesh ObterMalhaFaiscaCano()
        {
            return SalvarOuAtualizarMalhaAsset(PastaMateriais + "MalhaFaiscaCano.asset", "MalhaFaiscaCano", m =>
            {
                var verts = new List<Vector3>(16);
                var normais = new List<Vector3>(16);
                var uvs = new List<Vector2>(16);
                var cores = new List<Color32>(16);
                var tris = new List<int>(24);

                // Estrela de 4 pontas principais (cruz horizontal/vertical) + 4 pontas diagonais menores.
                AdicionarLosangoXY(verts, normais, uvs, cores, tris, 0.95f, 0.14f, 0f);
                AdicionarLosangoXY(verts, normais, uvs, cores, tris, 0.95f, 0.14f, 90f);
                AdicionarLosangoXY(verts, normais, uvs, cores, tris, 0.58f, 0.09f, 45f);
                AdicionarLosangoXY(verts, normais, uvs, cores, tris, 0.58f, 0.09f, 135f);

                m.SetVertices(verts);
                m.SetNormals(normais);
                m.SetUVs(0, uvs);
                m.SetColors(cores);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
            });
        }

        private static void AdicionarLosangoXY(
            List<Vector3> verts, List<Vector3> normais, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            float meioComprimento, float meiaLargura, float anguloGraus)
        {
            int b = verts.Count;
            float rad = anguloGraus * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            Vector3 eixoL = new Vector3(c * meioComprimento, s * meioComprimento, 0f);
            Vector3 eixoW = new Vector3(-s * meiaLargura, c * meiaLargura, 0f);
            var branco = new Color32(255, 255, 255, 255);

            verts.Add(-eixoL);
            verts.Add(eixoW);
            verts.Add(eixoL);
            verts.Add(-eixoW);
            for (int i = 0; i < 4; i++) { normais.Add(Vector3.forward); cores.Add(branco); }
            uvs.Add(new Vector2(0f, 0.5f));
            uvs.Add(new Vector2(0.5f, 1f));
            uvs.Add(new Vector2(1f, 0.5f));
            uvs.Add(new Vector2(0.5f, 0f));
            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
        }

        private static Material ObterMaterialBrilhoCano()
        {
            string caminho = PastaMateriais + "BrilhoCano.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            Shader emissivo = Shader.Find("Jogo/Emissivo") ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Emissivo.shader");
            if (mat == null)
            {
                mat = new Material(emissivo ?? Shader.Find("Jogo/Toon")) { name = "BrilhoCano" };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            if (emissivo != null && mat.shader != emissivo) mat.shader = emissivo;
            mat.SetColor("_CorBase", new Color(1f, 0.82f, 0.32f, 1f));
            mat.SetColor("_CorBrilho", new Color(1f, 0.99f, 0.90f, 1f));
            mat.SetFloat("_Intensidade", 2.6f);
            mat.SetFloat("_RuidoForca", 0.08f);
            mat.SetFloat("_PulsoVelocidade", 0f);
            mat.SetFloat("_PulsoAmplitude", 0f);
            mat.SetFloat("_BordaForca", 0.15f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
