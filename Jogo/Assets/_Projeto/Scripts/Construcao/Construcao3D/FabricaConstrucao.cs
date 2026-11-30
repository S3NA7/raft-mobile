using System;
using System.Collections.Generic;
using Jogo.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Construcao
{
    /// <summary>
    /// Carrega e instancia os modelos visuais da construção 3D a partir de
    /// <c>Resources/Modelos/Construcao/&lt;tipo&gt;</c> (com cache limpo em SubsystemRegistration).
    /// Quando o prefab ainda não existe, monta caixas simples com as medidas exatas do contrato
    /// usando o mesmo material de madeira da jangada (<c>Parede.prefab</c>).
    /// O objeto nasce na origem local; quem posiciona é o chamador via <c>LogicaConstrucao3D.Centro</c>.
    /// </summary>
    public static class FabricaConstrucao
    {
        private const string PrefixoRecursos = "Modelos/Construcao/";
        private const string CaminhoParedeAtual = "Modelos/Jangada/Parede";
        private const float EspessuraBorda = 0.12f;
        private const float EspessuraSuperficie = 0.20f;
        private const float LarguraVaoPorta = 0.90f;
        private const float AlturaVaoPorta = 2.05f;

        private static readonly Dictionary<string, GameObject> cachePrefabs =
            new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private static Material materialMadeira;
        private static Mesh malhaCubo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void LimparCache()
        {
            cachePrefabs.Clear();
            materialMadeira = null;
            malhaCubo = null;
        }

        /// <summary>
        /// Cria o modelo visual da peça na origem local de <paramref name="pai"/>.
        /// Usa o prefab em <c>Resources/Modelos/Construcao/&lt;tipo&gt;</c> quando disponível
        /// (e <c>Modelos/Jangada/Parede</c> como reserva de <c>meia_parede</c>); sem prefab, caixas simples.
        /// </summary>
        public static GameObject CriarModelo(string tipo, Transform pai)
        {
            GameObject prefab = ObterPrefab(tipo);
            if (prefab != null)
            {
                GameObject instancia = UnityEngine.Object.Instantiate(prefab, pai, false);
                instancia.name = "Peca_" + tipo;
                instancia.transform.localPosition = Vector3.zero;
                instancia.transform.localRotation = Quaternion.identity;
                return instancia;
            }
            return CriarCaixasSimples(tipo, pai);
        }

        /// <summary>
        /// Cria a folha articulada da porta com pivô na dobradiça esquerda e <see cref="BoxCollider"/>
        /// pronto para <see cref="PortaConstruida"/>. Se o prefab da porta já trouxer um filho "Folha",
        /// reaproveita a malha dele; caso contrário, monta a folha de reserva com o material de madeira.
        /// </summary>
        public static GameObject CriarFolhaPorta(Transform pai)
        {
            GameObject prefabPorta = ObterPrefab(TiposPeca.Porta);
            if (prefabPorta != null)
            {
                Transform origemFolha = ProcurarFilhoFolha(prefabPorta.transform);
                if (origemFolha != null)
                {
                    GameObject copia = UnityEngine.Object.Instantiate(origemFolha.gameObject, pai, false);
                    copia.name = "FolhaPorta";
                    copia.transform.localPosition = origemFolha.localPosition;
                    copia.transform.localRotation = origemFolha.localRotation;
                    copia.transform.localScale = origemFolha.localScale;
                    GarantirColisorFolha(copia);
                    return copia;
                }
            }

            var raiz = new GameObject("FolhaPorta");
            raiz.transform.SetParent(pai, false);
            raiz.transform.localPosition = new Vector3(-LarguraVaoPorta * 0.5f, 0f, 0f);
            raiz.transform.localRotation = Quaternion.identity;
            raiz.transform.localScale = Vector3.one;

            Material madeira = MaterialMadeira();
            Mesh cubo = ObterMalhaCubo();
            CriarCaixa(raiz.transform, "TabuaFolha",
                new Vector3(LarguraVaoPorta * 0.5f, (AlturaVaoPorta - 0.03f) * 0.5f, 0f),
                new Vector3(LarguraVaoPorta - 0.02f, AlturaVaoPorta - 0.03f, 0.06f),
                Quaternion.identity, cubo, madeira);
            GarantirColisorFolha(raiz);
            return raiz;
        }

        /// <summary>
        /// Monta o modelo de reserva em caixas simples com as medidas exatas do contrato e o material de madeira.
        /// Pivô na BASE para pilar, bordas e escadas; no TOPO (y = 0) para superfícies.
        /// </summary>
        public static GameObject CriarCaixasSimples(string tipo, Transform pai)
        {
            var raiz = new GameObject("Peca_" + (string.IsNullOrEmpty(tipo) ? "desconhecida" : tipo));
            Transform t = raiz.transform;
            t.SetParent(pai, false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;

            Material madeira = MaterialMadeira();
            Mesh cubo = ObterMalhaCubo();
            float c = MedidasJangada.Celula;       // 1,5 m
            float h = MedidasJangada.AlturaAndar;  // 2,4 m

            switch (tipo)
            {
                case TiposPeca.Pilar:
                    // Base em y = 0, topo em y = 2,4; colisão de raio 0,12 m.
                    CriarCaixa(t, "Pilar", new Vector3(0f, h * 0.5f, 0f), new Vector3(0.20f, h, 0.20f),
                        Quaternion.identity, cubo, madeira);
                    break;

                case TiposPeca.Parede:
                    CriarCaixa(t, "Parede", new Vector3(0f, h * 0.5f, 0f), new Vector3(c, h, EspessuraBorda),
                        Quaternion.identity, cubo, madeira);
                    break;

                case TiposPeca.MeiaParede:
                    CriarCaixa(t, "MeiaParede", new Vector3(0f, 0.60f, 0f), new Vector3(c, 1.20f, EspessuraBorda),
                        Quaternion.identity, cubo, madeira);
                    break;

                case TiposPeca.Janela:
                {
                    float lateralLargura = 0.30f;
                    float lateralX = (c - lateralLargura) * 0.5f;
                    CriarCaixa(t, "Peitoril", new Vector3(0f, 0.475f, 0f), new Vector3(c, 0.95f, EspessuraBorda),
                        Quaternion.identity, cubo, madeira);
                    CriarCaixa(t, "Verga", new Vector3(0f, 2.175f, 0f), new Vector3(c, h - 1.95f, EspessuraBorda),
                        Quaternion.identity, cubo, madeira);
                    CriarCaixa(t, "MontanteEsq", new Vector3(-lateralX, 1.45f, 0f), new Vector3(lateralLargura, 1.00f, EspessuraBorda),
                        Quaternion.identity, cubo, madeira);
                    CriarCaixa(t, "MontanteDir", new Vector3(lateralX, 1.45f, 0f), new Vector3(lateralLargura, 1.00f, EspessuraBorda),
                        Quaternion.identity, cubo, madeira);
                    break;
                }

                case TiposPeca.Porta:
                {
                    // Batente (combinado no setor) + filho "Folha" (usado no fantasma e ignorado pelo combinador).
                    float lateralLargura = (c - LarguraVaoPorta) * 0.5f;
                    float lateralX = (c - lateralLargura) * 0.5f;
                    float alturaVerga = h - AlturaVaoPorta;
                    CriarCaixa(t, "Verga", new Vector3(0f, AlturaVaoPorta + alturaVerga * 0.5f, 0f),
                        new Vector3(c, alturaVerga, EspessuraBorda), Quaternion.identity, cubo, madeira);
                    CriarCaixa(t, "BatenteEsq", new Vector3(-lateralX, AlturaVaoPorta * 0.5f, 0f),
                        new Vector3(lateralLargura, AlturaVaoPorta, EspessuraBorda), Quaternion.identity, cubo, madeira);
                    CriarCaixa(t, "BatenteDir", new Vector3(lateralX, AlturaVaoPorta * 0.5f, 0f),
                        new Vector3(lateralLargura, AlturaVaoPorta, EspessuraBorda), Quaternion.identity, cubo, madeira);

                    var folha = new GameObject("Folha");
                    folha.transform.SetParent(t, false);
                    folha.transform.localPosition = new Vector3(-LarguraVaoPorta * 0.5f, 0f, 0f);
                    CriarCaixa(folha.transform, "TabuaFolha",
                        new Vector3(LarguraVaoPorta * 0.5f, (AlturaVaoPorta - 0.03f) * 0.5f, 0f),
                        new Vector3(LarguraVaoPorta - 0.02f, AlturaVaoPorta - 0.03f, 0.06f),
                        Quaternion.identity, cubo, madeira);
                    break;
                }

                case TiposPeca.Cerca:
                    // Altura bloqueante = 0,85 m, largura = 1,5 m.
                    CriarCaixa(t, "PosteEsq", new Vector3(-0.68f, 0.425f, 0f), new Vector3(0.10f, 0.85f, 0.10f),
                        Quaternion.identity, cubo, madeira);
                    CriarCaixa(t, "PosteDir", new Vector3(0.68f, 0.425f, 0f), new Vector3(0.10f, 0.85f, 0.10f),
                        Quaternion.identity, cubo, madeira);
                    CriarCaixa(t, "TravessaSup", new Vector3(0f, 0.76f, 0f), new Vector3(c, 0.09f, 0.07f),
                        Quaternion.identity, cubo, madeira);
                    CriarCaixa(t, "TravessaInf", new Vector3(0f, 0.40f, 0f), new Vector3(c, 0.09f, 0.07f),
                        Quaternion.identity, cubo, madeira);
                    break;

                case TiposPeca.Piso:
                case TiposPeca.Telhado:
                    // Pivô no TOPO (y = 0), espessura 0,20 m para baixo.
                    CriarCaixa(t, "Superficie", new Vector3(0f, -EspessuraSuperficie * 0.5f, 0f),
                        new Vector3(c, EspessuraSuperficie, c), Quaternion.identity, cubo, madeira);
                    break;

                case TiposPeca.TelhadoInclinado:
                {
                    // Sobe de y = 0 (em z = -0,75) até y = +1,2 (em z = +0,75) na direção +Z local.
                    const float subida = 1.2f;
                    const float espessura = 0.18f;
                    float comprimento = Mathf.Sqrt(c * c + subida * subida);
                    float anguloRad = Mathf.Atan2(subida, c);
                    float anguloGraus = anguloRad * Mathf.Rad2Deg;
                    float meiaEsp = espessura * 0.5f;
                    // Desloca pela normal oposta para o topo passar exato em y = 0 (-Z) e y = 1,2 (+Z).
                    var centro = new Vector3(0f, subida * 0.5f - meiaEsp * Mathf.Cos(anguloRad),
                        meiaEsp * Mathf.Sin(anguloRad));
                    CriarCaixa(t, "TelhadoInclinado", centro, new Vector3(c, espessura, comprimento),
                        Quaternion.Euler(-anguloGraus, 0f, 0f), cubo, madeira);
                    break;
                }

                case TiposPeca.Escada:
                {
                    // Rampa de y = 0 (em z = -0,75) até y = 2,4 (em z = +0,75) na direção +Z local.
                    const int degraus = 6;
                    float passoZ = c / degraus;
                    float passoY = h / degraus;
                    for (int i = 0; i < degraus; i++)
                    {
                        float centroZ = -c * 0.5f + (i + 0.5f) * passoZ;
                        float topoY = (i + 1) * passoY;
                        CriarCaixa(t, "Degrau", new Vector3(0f, topoY - 0.04f, centroZ),
                            new Vector3(c * 0.90f, 0.08f, passoZ), Quaternion.identity, cubo, madeira);
                    }
                    float comprimento = Mathf.Sqrt(c * c + h * h);
                    float anguloGraus = Mathf.Atan2(h, c) * Mathf.Rad2Deg;
                    Quaternion inclinado = Quaternion.Euler(-anguloGraus, 0f, 0f);
                    CriarCaixa(t, "LongarinaEsq", new Vector3(-0.69f, h * 0.5f, 0f),
                        new Vector3(0.09f, 0.14f, comprimento), inclinado, cubo, madeira);
                    CriarCaixa(t, "LongarinaDir", new Vector3(0.69f, h * 0.5f, 0f),
                        new Vector3(0.09f, 0.14f, comprimento), inclinado, cubo, madeira);
                    break;
                }

                case TiposPeca.EscadaMao:
                {
                    // Encostada na borda +Z local (z = +0,66 m, dentro dos 0,35 m da borda +0,75 m).
                    const float zEncosto = 0.66f;
                    CriarCaixa(t, "MontanteEsq", new Vector3(-0.24f, h * 0.5f, zEncosto),
                        new Vector3(0.06f, h, 0.06f), Quaternion.identity, cubo, madeira);
                    CriarCaixa(t, "MontanteDir", new Vector3(0.24f, h * 0.5f, zEncosto),
                        new Vector3(0.06f, h, 0.06f), Quaternion.identity, cubo, madeira);
                    const int travessas = 7;
                    for (int i = 0; i < travessas; i++)
                    {
                        float y = 0.30f + i * 0.30f;
                        CriarCaixa(t, "DegrauMao", new Vector3(0f, y, zEncosto),
                            new Vector3(0.48f, 0.04f, 0.05f), Quaternion.identity, cubo, madeira);
                    }
                    break;
                }

                default:
                    CriarCaixa(t, "Caixa", new Vector3(0f, 0.5f, 0f), Vector3.one,
                        Quaternion.identity, cubo, madeira);
                    break;
            }

            return raiz;
        }

        /// <summary>Material de madeira da jangada aprovado (extraído de <c>Parede.prefab</c>, sem criar material novo).</summary>
        public static Material MaterialMadeira()
        {
            if (materialMadeira != null) return materialMadeira;

            GameObject parede = Resources.Load<GameObject>(CaminhoParedeAtual);
            if (parede != null)
            {
                MeshRenderer mr = parede.GetComponentInChildren<MeshRenderer>(true);
                if (mr != null && mr.sharedMaterial != null)
                {
                    materialMadeira = mr.sharedMaterial;
                    return materialMadeira;
                }
            }

            materialMadeira = Resources.Load<Material>("MaterialBase");
            if (materialMadeira == null)
            {
                Shader shader = Shader.Find("Jogo/Toon") ?? Shader.Find("Universal Render Pipeline/Lit");
                if (shader != null) materialMadeira = new Material(shader);
            }
            return materialMadeira;
        }

        /// <summary>Indica se a subárvore representa a folha articulada da porta (fica fora do combinador estático).</summary>
        internal static bool EhFolhaPorta(Transform t)
        {
            if (t == null) return false;
            if (t.TryGetComponent<PortaConstruida>(out _)) return true;
            string nome = t.name;
            return !string.IsNullOrEmpty(nome) &&
                nome.StartsWith("Folha", StringComparison.OrdinalIgnoreCase);
        }

        private static GameObject ObterPrefab(string tipo)
        {
            if (string.IsNullOrEmpty(tipo)) return null;
            if (cachePrefabs.TryGetValue(tipo, out GameObject prefab))
            {
                // Objeto destruído no editor precisa ser recarregado.
                if (ReferenceEquals(prefab, null) || prefab != null) return prefab;
            }

            prefab = Resources.Load<GameObject>(PrefixoRecursos + tipo);
            if (prefab == null && tipo == TiposPeca.MeiaParede)
            {
                prefab = Resources.Load<GameObject>(CaminhoParedeAtual);
            }
            cachePrefabs[tipo] = prefab;
            return prefab;
        }

        private static Transform ProcurarFilhoFolha(Transform raiz)
        {
            for (int i = 0; i < raiz.childCount; i++)
            {
                Transform filho = raiz.GetChild(i);
                if (EhFolhaPorta(filho)) return filho;
                Transform encontrado = ProcurarFilhoFolha(filho);
                if (encontrado != null) return encontrado;
            }
            return null;
        }

        private static void GarantirColisorFolha(GameObject folha)
        {
            if (folha.GetComponentInChildren<Collider>(true) != null) return;
            BoxCollider colisor = folha.AddComponent<BoxCollider>();
            colisor.center = new Vector3(LarguraVaoPorta * 0.5f, AlturaVaoPorta * 0.5f, 0f);
            colisor.size = new Vector3(LarguraVaoPorta, AlturaVaoPorta, 0.14f);
        }

        private static Mesh ObterMalhaCubo()
        {
            if (malhaCubo != null) return malhaCubo;
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (temp.TryGetComponent(out MeshFilter filtro)) malhaCubo = filtro.sharedMesh;
            temp.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(temp);
            else UnityEngine.Object.DestroyImmediate(temp);
            return malhaCubo;
        }

        private static void CriarCaixa(Transform pai, string nome, Vector3 centro, Vector3 escala,
            Quaternion rotacao, Mesh cubo, Material material)
        {
            var parte = new GameObject(nome);
            Transform t = parte.transform;
            t.SetParent(pai, false);
            t.localPosition = centro;
            t.localRotation = rotacao;
            t.localScale = escala;

            MeshFilter mf = parte.AddComponent<MeshFilter>();
            mf.sharedMesh = cubo;
            MeshRenderer mr = parte.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }
    }
}
