using System.Collections.Generic;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Monta os modelos 3D simples (estilo cartoon, feitos de cubos/esferas/cilindros)
    /// para itens, estações e o tubarão. Trocar por modelos de verdade depois é só
    /// mudar o que estes métodos criam.
    /// </summary>
    public static class FabricaVisual
    {
        private static readonly Dictionary<Color, Material> comLuz = new Dictionary<Color, Material>();
        private static readonly Dictionary<Color, Material> semLuz = new Dictionary<Color, Material>();
        private static Material baseComLuz;
        private static Material baseSemLuz;
        private static int alternadorBarril;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            comLuz.Clear();
            semLuz.Clear();
            baseComLuz = null;
            baseSemLuz = null;
            alternadorBarril = 0;
        }

        /// <summary>Material cartoon (iluminado) de uma cor. Reaproveitado entre objetos.</summary>
        public static Material Material(Color cor)
        {
            if (!comLuz.TryGetValue(cor, out Material material) || material == null)
            {
                if (baseComLuz == null)
                {
                    // Os materiais base ficam em Resources para o shader ir junto no build do celular.
                    baseComLuz = Resources.Load<Material>("MaterialBase");
                    if (baseComLuz == null) baseComLuz = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                }
                material = new Material(baseComLuz);
                material.SetColor("_BaseColor", cor);
                material.SetFloat("_Smoothness", 0.1f);
                comLuz[cor] = material;
            }
            return material;
        }

        /// <summary>Material sem iluminação (cor chapada), para cordas e marcadores.</summary>
        public static Material MaterialSemLuz(Color cor)
        {
            if (!semLuz.TryGetValue(cor, out Material material) || material == null)
            {
                if (baseSemLuz == null)
                {
                    baseSemLuz = Resources.Load<Material>("MaterialSemLuz");
                    if (baseSemLuz == null) baseSemLuz = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                }
                material = new Material(baseSemLuz);
                material.SetColor("_BaseColor", cor);
                semLuz[cor] = material;
            }
            return material;
        }

        /// <summary>Cria uma parte (primitivo) sem colisor, filha de <paramref name="pai"/>.</summary>
        public static GameObject Parte(PrimitiveType tipo, Transform pai, Vector3 posicao, Vector3 escala, Color cor, Vector3 rotacao = default)
        {
            GameObject parte = GameObject.CreatePrimitive(tipo);
            Object.Destroy(parte.GetComponent<Collider>());
            parte.transform.SetParent(pai, false);
            parte.transform.localPosition = posicao;
            parte.transform.localScale = escala;
            parte.transform.localRotation = Quaternion.Euler(rotacao);
            var desenho = parte.GetComponent<MeshRenderer>();
            desenho.sharedMaterial = Material(cor);
            desenho.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return parte;
        }

        /// <summary>Modelo de um item solto no mundo (boiando ou no chão da ilha).</summary>
        public static GameObject CriarItem(ItemDefinicao item, Vector3 posicao)
        {
            var raiz = new GameObject(item.nome);
            raiz.transform.position = posicao;
            Transform t = raiz.transform;
            GameObject modelo = item.prefabVisual != null ? item.prefabVisual : CarregarModeloItem(item.id);
            if (modelo != null)
            {
                // Só monta quando o pool está vazio. A raiz continua pertencendo ao ItemFlutuante.
                Object.Instantiate(modelo, t, false);
                return raiz;
            }

            Color cor = item.cor;
            Color escuro = cor * 0.7f;
            escuro.a = 1f;

            switch (item.forma)
            {
                case FormaItem.Tabua:
                    Parte(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.95f, 0.07f, 0.22f), cor);
                    break;
                case FormaItem.Folha:
                    Parte(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.75f, 0.02f, 0.28f), cor, new Vector3(0f, 20f, 0f));
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.01f, 0f), new Vector3(0.7f, 0.02f, 0.24f), escuro, new Vector3(0f, -25f, 0f));
                    break;
                case FormaItem.Plastico:
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.05f, 0f), new Vector3(0.38f, 0.26f, 0.28f), cor, new Vector3(0f, 15f, 8f));
                    break;
                case FormaItem.Barril:
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0f, 0.1f, 0f), new Vector3(0.55f, 0.32f, 0.55f), cor, new Vector3(90f, 0f, 0f));
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0f, 0.1f, 0.18f), new Vector3(0.58f, 0.03f, 0.58f), new Color(0.25f, 0.2f, 0.18f), new Vector3(90f, 0f, 0f));
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0f, 0.1f, -0.18f), new Vector3(0.58f, 0.03f, 0.58f), new Color(0.25f, 0.2f, 0.18f), new Vector3(90f, 0f, 0f));
                    break;
                case FormaItem.Batata:
                    Parte(PrimitiveType.Sphere, t, new Vector3(0f, 0.06f, 0f), new Vector3(0.2f, 0.14f, 0.15f), cor);
                    break;
                case FormaItem.Pedra:
                    Parte(PrimitiveType.Sphere, t, new Vector3(0f, 0.08f, 0f), new Vector3(0.32f, 0.2f, 0.28f), cor);
                    break;
                case FormaItem.PecaMotor:
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.1f, 0f), new Vector3(0.36f, 0.2f, 0.3f), cor);
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0f, 0.24f, 0f), new Vector3(0.18f, 0.08f, 0.18f), new Color(0.85f, 0.55f, 0.2f));
                    break;
                case FormaItem.Peixe:
                    Parte(PrimitiveType.Sphere, t, new Vector3(0f, 0.06f, 0f), new Vector3(0.14f, 0.12f, 0.36f), cor);
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.06f, -0.22f), new Vector3(0.02f, 0.14f, 0.12f), escuro, new Vector3(45f, 0f, 0f));
                    break;
                case FormaItem.Carne:
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.06f, 0f), new Vector3(0.34f, 0.1f, 0.24f), cor, new Vector3(0f, 25f, 0f));
                    break;
                case FormaItem.Coco:
                    Parte(PrimitiveType.Sphere, t, new Vector3(0f, 0.12f, 0f), Vector3.one * 0.24f, cor);
                    break;
                case FormaItem.Vara:
                case FormaItem.Lanca:
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0f, 0.04f, 0f), new Vector3(0.05f, 0.6f, 0.05f), cor, new Vector3(90f, 0f, 0f));
                    break;
                default:
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.1f, 0f), new Vector3(0.3f, 0.2f, 0.3f), cor);
                    break;
            }
            return raiz;
        }

        /// <summary>
        /// B4: para "barril", alterna deterministicamente entre barril de madeira com aros escuros (2/3)
        /// e caixote de madeira com ripas claras (1/3), ambos reconhecíveis de longe e reaproveitados pelo pool.
        /// </summary>
        private static GameObject CarregarModeloItem(string id)
        {
            if (id == "barril")
            {
                int passo = alternadorBarril++;
                if (passo % 3 == 2)
                {
                    var caixote = Resources.Load<GameObject>("Modelos/Itens/caixote_entulho");
                    if (caixote != null) return caixote;
                }
            }
            return Resources.Load<GameObject>("Modelos/Itens/" + id);
        }

        private static readonly Color Madeira = new Color(0.62f, 0.43f, 0.26f);
        private static readonly Color MadeiraEscura = new Color(0.45f, 0.3f, 0.18f);
        private static readonly Color Corda = new Color(0.86f, 0.76f, 0.52f);

        /// <summary>
        /// Modelo de uma estação colocada na jangada. Algumas partes têm nome porque são
        /// animadas pelo EstacaoVisual ("Broto" da horta, "Giratorio"/"Pano" da vela, "Mastro/Bandeira").
        /// </summary>
        public static GameObject CriarEstacao(string tipo, Transform pai)
        {
            // P3-05: estação montada com modelos dos pacotes (MontarEstacoes); sem ela, as primitivas antigas.
            var modelo = Resources.Load<GameObject>("Modelos/Estacoes/" + tipo);
            if (modelo != null)
            {
                GameObject pronta = Object.Instantiate(modelo, pai, false);
                pronta.name = "Estacao " + tipo;
                return pronta;
            }

            var raiz = new GameObject("Estacao " + tipo);
            raiz.transform.SetParent(pai, false);
            Transform t = raiz.transform;
            Vector3 centroColisor = new Vector3(0f, 0.4f, 0f);
            Vector3 tamanhoColisor = new Vector3(0.8f, 0.8f, 0.8f);

            switch (tipo)
            {
                case "purificador":
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.15f, 0f), new Vector3(0.7f, 0.3f, 0.7f), new Color(0.55f, 0.6f, 0.68f));
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0f, 0.5f, 0f), new Vector3(0.45f, 0.2f, 0.45f), new Color(0.55f, 0.85f, 1f));
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.73f, 0f), new Vector3(0.5f, 0.06f, 0.5f), new Color(0.85f, 0.88f, 0.92f));
                    Parte(PrimitiveType.Cube, t, new Vector3(0.3f, 0.12f, 0.3f), new Vector3(0.18f, 0.12f, 0.18f), new Color(1f, 0.55f, 0.15f));
                    break;

                case "grelha":
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.12f, 0f), new Vector3(0.8f, 0.24f, 0.6f), new Color(0.5f, 0.5f, 0.52f));
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.27f, 0f), new Vector3(0.84f, 0.05f, 0.64f), new Color(0.2f, 0.2f, 0.22f));
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.2f, 0f), new Vector3(0.4f, 0.08f, 0.3f), new Color(1f, 0.5f, 0.1f));
                    break;

                case "rede":
                    // Moldura com rede pendurada para fora da jangada (eixo +Z), metade dentro da água.
                    Parte(PrimitiveType.Cylinder, t, new Vector3(-0.62f, 0.25f, 0.85f), new Vector3(0.07f, 0.55f, 0.07f), MadeiraEscura);
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0.62f, 0.25f, 0.85f), new Vector3(0.07f, 0.55f, 0.07f), MadeiraEscura);
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.75f, 0.85f), new Vector3(1.32f, 0.07f, 0.07f), Madeira);
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.05f, 0.45f), new Vector3(1.3f, 0.06f, 0.9f), Madeira);
                    for (int i = 0; i < 6; i++)
                    {
                        float x = -0.5f + i * 0.2f;
                        Parte(PrimitiveType.Cube, t, new Vector3(x, 0.15f, 0.88f), new Vector3(0.02f, 1.2f, 0.02f), Corda);
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        float y = -0.35f + i * 0.25f;
                        Parte(PrimitiveType.Cube, t, new Vector3(0f, y, 0.88f), new Vector3(1.2f, 0.02f, 0.02f), Corda);
                    }
                    centroColisor = new Vector3(0f, 0.3f, 0.6f);
                    tamanhoColisor = new Vector3(1.4f, 0.9f, 1f);
                    break;

                case "horta":
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.12f, 0f), new Vector3(1.1f, 0.24f, 1.1f), MadeiraEscura);
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.25f, 0f), new Vector3(0.98f, 0.04f, 0.98f), new Color(0.35f, 0.24f, 0.15f));
                    var broto = new GameObject("Broto").transform;
                    broto.SetParent(t, false);
                    broto.localPosition = new Vector3(0f, 0.27f, 0f);
                    for (int i = 0; i < 4; i++)
                    {
                        var planta = new Vector3((i % 2 - 0.5f) * 0.5f, 0f, (i / 2 - 0.5f) * 0.5f);
                        Parte(PrimitiveType.Cylinder, broto, planta + new Vector3(0f, 0.15f, 0f), new Vector3(0.04f, 0.15f, 0.04f), new Color(0.3f, 0.6f, 0.2f));
                        Parte(PrimitiveType.Sphere, broto, planta + new Vector3(0f, 0.32f, 0f), new Vector3(0.26f, 0.12f, 0.26f), new Color(0.35f, 0.72f, 0.28f));
                    }
                    broto.gameObject.SetActive(false);
                    centroColisor = new Vector3(0f, 0.3f, 0f);
                    tamanhoColisor = new Vector3(1.1f, 0.6f, 1.1f);
                    break;

                case "vela":
                    var mastro = new GameObject("Mastro").transform;
                    mastro.SetParent(t, false);
                    Parte(PrimitiveType.Cylinder, mastro, new Vector3(0f, 1.6f, 0f), new Vector3(0.1f, 1.6f, 0.1f), MadeiraEscura);
                    var bandeira = new GameObject("Bandeira").transform;
                    bandeira.SetParent(mastro, false);
                    bandeira.localPosition = new Vector3(0f, 3.15f, 0f);
                    Parte(PrimitiveType.Cube, bandeira, new Vector3(0f, 0f, 0.22f), new Vector3(0.02f, 0.14f, 0.44f), new Color(0.85f, 0.2f, 0.18f));

                    var giratorio = new GameObject("Giratorio").transform;
                    giratorio.SetParent(t, false);
                    Parte(PrimitiveType.Cube, giratorio, new Vector3(0f, 0.7f, -0.05f), new Vector3(1.5f, 0.07f, 0.07f), Madeira);
                    var pano = new GameObject("Pano").transform;
                    pano.SetParent(giratorio, false);
                    Parte(PrimitiveType.Cube, pano, new Vector3(0f, 1.85f, -0.12f), new Vector3(1.45f, 2.2f, 0.03f), new Color(0.96f, 0.93f, 0.85f));
                    Parte(PrimitiveType.Cube, pano, new Vector3(0f, 1.85f, -0.14f), new Vector3(1.47f, 0.08f, 0.03f), new Color(0.85f, 0.25f, 0.2f));
                    pano.gameObject.SetActive(false);
                    centroColisor = new Vector3(0f, 0.8f, 0f);
                    tamanhoColisor = new Vector3(0.7f, 1.6f, 0.7f);
                    break;

                case "cama":
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.12f, 0f), new Vector3(0.75f, 0.24f, 1.25f), Madeira);
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.28f, 0.05f), new Vector3(0.66f, 0.1f, 1.08f), new Color(0.82f, 0.72f, 0.5f));
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.36f, -0.42f), new Vector3(0.5f, 0.08f, 0.25f), new Color(0.95f, 0.93f, 0.88f));
                    centroColisor = new Vector3(0f, 0.2f, 0f);
                    tamanhoColisor = new Vector3(0.8f, 0.45f, 1.3f);
                    break;

                default:
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.3f, 0f), new Vector3(0.6f, 0.6f, 0.6f), Madeira);
                    break;
            }

            var colisor = raiz.AddComponent<BoxCollider>();
            colisor.center = centroColisor;
            colisor.size = tamanhoColisor;
            return raiz;
        }

        /// <summary>Parede de tábuas numa borda da jangada (centrada na borda, de pé).</summary>
        public static GameObject CriarParede(Transform pai, float tamanhoCelula)
        {
            // P3-04: parede modelada no Blender (tábuas com frestas, postes e corda); sem ela, a antiga.
            var modelo = Resources.Load<GameObject>("Modelos/Jangada/Parede");
            if (modelo != null)
            {
                GameObject parede = Object.Instantiate(modelo, pai, false);
                parede.name = "Parede";
                parede.transform.localScale = new Vector3(tamanhoCelula / 1.5f, 1f, 1f);
                var caixa = parede.GetComponent<BoxCollider>() ?? parede.AddComponent<BoxCollider>();
                caixa.size = new Vector3(1.5f, 1.3f, 0.12f);
                caixa.center = new Vector3(0f, 0.65f, 0f);
                return parede;
            }
            return CriarParedeAntiga(pai, tamanhoCelula);
        }

        private static GameObject CriarParedeAntiga(Transform pai, float largura)
        {
            var raiz = new GameObject("Parede");
            raiz.transform.SetParent(pai, false);
            Transform t = raiz.transform;
            Color[] cores = { Madeira, new Color(0.7f, 0.5f, 0.3f), Madeira, MadeiraEscura };
            for (int i = 0; i < 4; i++)
            {
                Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.17f + i * 0.32f, 0f), new Vector3(largura * 0.98f, 0.3f, 0.08f), cores[i]);
            }
            Parte(PrimitiveType.Cube, t, new Vector3(-largura * 0.45f, 0.65f, 0f), new Vector3(0.1f, 1.3f, 0.12f), MadeiraEscura);
            Parte(PrimitiveType.Cube, t, new Vector3(largura * 0.45f, 0.65f, 0f), new Vector3(0.1f, 1.3f, 0.12f), MadeiraEscura);

            var colisor = raiz.AddComponent<BoxCollider>();
            colisor.center = new Vector3(0f, 0.65f, 0f);
            colisor.size = new Vector3(largura, 1.3f, 0.12f);
            return raiz;
        }

        /// <summary>Modelo da ferramenta na mão do jogador (aponta para a frente, eixo +Z).</summary>
        public static GameObject CriarFerramenta(string id, Transform mao)
        {
            // P4-04: ferramenta modelada no Blender (Resources/Modelos/Ferramentas); sem ela, as primitivas.
            var item = BancoItens.Item(id);
            var modelo = item != null && item.prefabVisual != null ? item.prefabVisual : Resources.Load<GameObject>("Modelos/Ferramentas/" + id);
            if (modelo != null)
            {
                GameObject pronta = Object.Instantiate(modelo, mao, false);
                pronta.name = "Ferramenta " + id;
                // Na mão, em primeira pessoa: menor e de lado (não tapa o meio da tela).
                pronta.transform.localScale = Vector3.one * 0.55f;
                pronta.transform.localRotation = Quaternion.Euler(-15f, 30f, -10f);
                return pronta;
            }
            var raiz = new GameObject("Ferramenta " + id);
            raiz.transform.SetParent(mao, false);
            Transform t = raiz.transform;
            switch (id)
            {
                case "gancho":
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0f, -0.05f, 0.05f), new Vector3(0.04f, 0.12f, 0.04f), new Color(0.3f, 0.3f, 0.33f));
                    Parte(PrimitiveType.Sphere, t, new Vector3(0f, 0.08f, 0.05f), Vector3.one * 0.08f, new Color(0.3f, 0.3f, 0.33f));
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0f, -0.2f, 0.05f), new Vector3(0.025f, 0.08f, 0.025f), Corda);
                    break;
                case "vara":
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0f, 0.1f, 0.35f), new Vector3(0.03f, 0.45f, 0.03f), Madeira, new Vector3(60f, 0f, 0f));
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0f, -0.08f, 0.02f), new Vector3(0.08f, 0.02f, 0.08f), new Color(0.3f, 0.3f, 0.33f), new Vector3(0f, 0f, 90f));
                    break;
                case "lanca":
                    Parte(PrimitiveType.Cylinder, t, new Vector3(0f, -0.05f, 0.35f), new Vector3(0.035f, 0.6f, 0.035f), Madeira, new Vector3(80f, 0f, 0f));
                    Parte(PrimitiveType.Cube, t, new Vector3(0f, 0.05f, 0.95f), new Vector3(0.06f, 0.06f, 0.18f), new Color(0.75f, 0.75f, 0.78f), new Vector3(-10f, 0f, 45f));
                    break;
            }
            return raiz;
        }
    }
}
