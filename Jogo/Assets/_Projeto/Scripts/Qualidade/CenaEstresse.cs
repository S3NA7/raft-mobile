using System.Collections;
using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Itens;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Monta, ao abrir a cena de estresse (C0-07), o pior caso previsto para medir desempenho:
    /// jangada 10×10, dois andares de peças PROVISÓRIAS (blocos de madeira, combinados numa malha
    /// por andar, como a construção final vai fazer — seção 7.4), 60 entulhos boiando e a ilha à vista.
    /// O tubarão e a chuva já vêm na cena (Jogo > Montar cena de estresse).
    ///
    /// A cena de estresse não usa o save do jogador (Partida.usarSave desligado).
    /// </summary>
    public class CenaEstresse : MonoBehaviour
    {
        [SerializeField] private int ladoJangada = 10;
        [SerializeField] private int andares = 2;
        [SerializeField] private float alturaAndar = 2.6f;
        [SerializeField] private int quantidadeEntulho = 60;
        [Tooltip("Perto o bastante para a neblina não esconder (ela fecha por volta de 115 m).")]
        [SerializeField] private float distanciaIlha = 90f;

        private static readonly string[] TiposEntulho = { "tabua", "plastico", "folha", "barril" };
        private static readonly Color CorMadeira = new Color(0.74f, 0.52f, 0.31f);

        private Jangada jangadaMontada;
        private float relogioReposicao;
        private int proximoTipo;

        /// <summary>
        /// O gerador normal tira o entulho que fica para trás e só repõe até o limite dele: aqui a cena
        /// mantém sempre os 60 boiando, para a medição longa ter a carga prevista.
        /// </summary>
        private void Update()
        {
            if (jangadaMontada == null) return;
            relogioReposicao += Time.deltaTime;
            if (relogioReposicao < 0.5f) return;
            relogioReposicao = 0f;

            int boiando = 0;
            List<ItemFlutuante> todos = ItemFlutuante.Todos;
            for (int i = 0; i < todos.Count; i++) if (todos[i].Boiando && !todos[i].Preso) boiando++;
            for (int i = boiando; i < quantidadeEntulho; i++) SoltarUm(jangadaMontada.CentroMundo);
        }

        private IEnumerator Start()
        {
            // Espera um quadro: a Partida e a Jangada terminam de montar o jogo novo primeiro.
            yield return null;

            Jangada jangada = FindAnyObjectByType<Jangada>();
            if (jangada == null)
            {
                Debug.LogError("[Estresse] Não achei a jangada na cena.");
                yield break;
            }

            AumentarJangada(jangada);
#if ESTRESSE_CASA
            // APK -EstresseCasa (V1-02): a maior casa que o jogador pode construir, com as peças de verdade.
            CasaDeProva.Resultado casa = CasaDeProva.Montar(jangada);
            jangada.Combinador3D.RefazerAgora();
            int decoracoes = CasaDeProva.Decorar(jangada);
            Debug.Log($"[Estresse] Casa: {decoracoes} decorações, {casa.pecas} peças, {casa.recusadas} recusadas, {jangada.Combinador3D.Chamadas} chamadas, " +
                      $"{jangada.Combinador3D.Triangulos} triângulos.");
#else
            for (int andar = 1; andar <= andares; andar++) CriarAndar(jangada, andar);
#endif
            // As 6 estações na borda direita (custo de desenho real e para aparecerem nos prints).
            string[] estacoes = { "purificador", "grelha", "horta", "cama", "vela", "rede" };
            // Frente 2-B3: na borda direita, da metade de trás até o meio. Na fileira da frente elas ficavam
            // coladas nas câmeras das vistas 01 e 09 (o mastro tapava a vista 01).
            int bordaDireita = ladoJangada / 2 - 1;
            int tras = -ladoJangada / 2 + 1;
            for (int i = 0; i < estacoes.Length; i++)
            {
                // A rede precisa apontar para a água (+X), não para a próxima fundação (+Z).
                float angulo = estacoes[i] == "rede" ? 90f : 0f;
                jangada.AdicionarEstacao(new Vector2Int(bordaDireita, tras + i), estacoes[i], angulo);
            }
            for (int i = 0; i < quantidadeEntulho; i++) SoltarUm(jangada.CentroMundo);
            PosicionarIlha(jangada);
            // Pior caso do clima (P1-06): tempestade forte, com chuva, ondas maiores e relâmpagos.
            if (Tempestade.Instancia != null) Tempestade.Instancia.Definir(1f, imediato: true);
            jangadaMontada = jangada; // daqui em diante o Update repõe o entulho
            if (EstresseIlha.Bioma != null) gameObject.AddComponent<EstresseIlha>(); // APK -EstresseIlha <bioma>
#if ESTRESSE_NAVIO
            gameObject.AddComponent<EstresseNavio>(); // APK -EstresseNavio 1|2
#endif
            Debug.Log($"[Estresse] Montada: jangada {ladoJangada}×{ladoJangada}, {andares} andares provisórios, " +
                      $"{quantidadeEntulho} entulhos, ilha a {distanciaIlha:0} m.");
        }

        private void AumentarJangada(Jangada jangada)
        {
            int inicio = -ladoJangada / 2;
            for (int x = inicio; x < inicio + ladoJangada; x++)
            {
                for (int z = inicio; z < inicio + ladoJangada; z++) jangada.AdicionarFundacao(new Vector2Int(x, z));
            }
        }

        /// <summary>Um andar: piso em cada célula, paredes na borda e pilares a cada 2 células, numa malha só.</summary>
        private void CriarAndar(Jangada jangada, int andar)
        {
            float lado = jangada.TamanhoCelula;
            float y = andar * alturaAndar;
            int inicio = -ladoJangada / 2;
            int fim = inicio + ladoJangada - 1;
            var pecas = new List<CombineInstance>();
            Mesh cubo = MalhaCubo();

            for (int x = inicio; x <= fim; x++)
            {
                for (int z = inicio; z <= fim; z++)
                {
                    Vector3 centro = jangada.PosicaoLocal(new Vector2Int(x, z));
                    Adicionar(pecas, cubo, centro + new Vector3(0f, y, 0f), new Vector3(lado * 0.98f, 0.12f, lado * 0.98f));

                    // Paredes nas bordas do andar.
                    if (x == inicio) Adicionar(pecas, cubo, centro + new Vector3(-lado / 2f, y + 1.1f, 0f), new Vector3(0.1f, 2.2f, lado));
                    if (x == fim) Adicionar(pecas, cubo, centro + new Vector3(lado / 2f, y + 1.1f, 0f), new Vector3(0.1f, 2.2f, lado));
                    if (z == inicio) Adicionar(pecas, cubo, centro + new Vector3(0f, y + 1.1f, -lado / 2f), new Vector3(lado, 2.2f, 0.1f));
                    if (z == fim) Adicionar(pecas, cubo, centro + new Vector3(0f, y + 1.1f, lado / 2f), new Vector3(lado, 2.2f, 0.1f));

                    // Pilares (andar de baixo até este piso) a cada 2 células.
                    if ((x - inicio) % 2 == 0 && (z - inicio) % 2 == 0)
                    {
                        Vector3 quina = centro + new Vector3(-lado / 2f, y - alturaAndar / 2f, -lado / 2f);
                        Adicionar(pecas, cubo, quina, new Vector3(0.18f, alturaAndar, 0.18f));
                    }
                }
            }

            var malha = new Mesh { name = $"AndarProvisorio{andar}" };
            malha.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            malha.CombineMeshes(pecas.ToArray(), true, true);
            malha.RecalculateBounds();

            var objeto = new GameObject($"Andar provisório {andar}");
            objeto.transform.SetParent(jangada.transform, false);
            objeto.AddComponent<MeshFilter>().sharedMesh = malha;
            objeto.AddComponent<MeshRenderer>().sharedMaterial = FabricaVisual.Material(CorMadeira);
        }

        private static void Adicionar(List<CombineInstance> pecas, Mesh cubo, Vector3 posicao, Vector3 escala)
        {
            pecas.Add(new CombineInstance { mesh = cubo, transform = Matrix4x4.TRS(posicao, Quaternion.identity, escala) });
        }

        private static Mesh MalhaCubo()
        {
            GameObject temporario = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh malha = temporario.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temporario);
            return malha;
        }

        /// <summary>Solta um entulho boiando num anel de 12 a 45 m em volta da jangada.</summary>
        private void SoltarUm(Vector3 centro)
        {
            ItemDefinicao item = BancoItens.Item(TiposEntulho[proximoTipo]);
            proximoTipo = (proximoTipo + 1) % TiposEntulho.Length;
            if (item == null) return;
            float angulo = Random.value * Mathf.PI * 2f;
            float distancia = Random.Range(12f, 45f);
            Vector3 posicao = centro + new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo)) * distancia;
            posicao.y = 0f;
            ItemFlutuante.Criar(item, posicao);
        }

        private void PosicionarIlha(Jangada jangada)
        {
            Ilha ilha = FindAnyObjectByType<Ilha>();
            if (ilha == null) return;
            Vector3 frente = jangada.transform.forward;
            frente.y = 0f;
            Vector3 posicao = jangada.CentroMundo + frente.normalized * distanciaIlha;
            posicao.y = 0f;
            ilha.Posicionar(posicao, new List<string>());
        }
    }
}
