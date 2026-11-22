using System.Collections.Generic;
using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// O gancho: segurar o botão carrega a força, soltar lança na direção da mira
    /// (com uma ajudinha para acertar o entulho mais próximo da mira). Depois que cai
    /// na água, segurar o mesmo botão recolhe. O que encostar no gancho vem junto.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class GanchoJogador : MonoBehaviour
    {
        private enum Estado { Guardado, Carregando, Voando, NaAgua }

        [SerializeField] private JogadorControle jogador;
        [SerializeField] private Transform mao;
        [SerializeField] private FerramentasJogador ferramentas;

        [Header("Arremesso")]
        [SerializeField] private float forcaMinima = 5f;
        [SerializeField] private float forcaMaxima = 15f;
        [SerializeField] private float tempoCarga = 1f;
        [SerializeField] private float gravidade = -14f;

        [Header("Recolher e pegar")]
        [SerializeField] private float velocidadeRecolher = 6f;
        [SerializeField] private float raioPegar = 1.1f;
        [SerializeField] private float distanciaMaxima = 30f;

        [Header("Mira assistida")]
        [SerializeField] private float alcanceAssistencia = 16f;
        [SerializeField] private float anguloAssistencia = 12f;
        [SerializeField, Range(0f, 1f)] private float intensidadeAssistencia = 0.6f;

        private Estado estado;
        private float forca;
        private Vector3 posicao;
        private Vector3 velocidade;
        private Transform ponta;
        private LineRenderer corda;
        private readonly List<ItemFlutuante> presos = new List<ItemFlutuante>();

        public bool Carregando => estado == Estado.Carregando;
        public float Forca => estado == Estado.Carregando ? forca : 0f;
        public bool Fora => estado == Estado.Voando || estado == Estado.NaAgua;

        private void Awake()
        {
            OrigemFlutuante.Recentrou += AoRecentrar;
            if (ferramentas == null) ferramentas = GetComponent<FerramentasJogador>();
            var objetoPonta = new GameObject("Ponta do gancho");
            ponta = objetoPonta.transform;
            FabricaVisual.Parte(PrimitiveType.Sphere, ponta, Vector3.zero, Vector3.one * 0.18f, new Color(0.3f, 0.3f, 0.33f));
            FabricaVisual.Parte(PrimitiveType.Cube, ponta, new Vector3(0f, 0.08f, 0f), new Vector3(0.05f, 0.18f, 0.05f), new Color(0.3f, 0.3f, 0.33f));

            corda = objetoPonta.AddComponent<LineRenderer>();
            corda.positionCount = 2;
            corda.startWidth = corda.endWidth = 0.025f;
            corda.sharedMaterial = FabricaVisual.MaterialSemLuz(new Color(0.85f, 0.75f, 0.5f));
            corda.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            corda.useWorldSpace = true;

            AtualizarVisual();
        }

        // Continua inscrito mesmo desabilitado: a posição guardada também precisa acompanhar o mundo.
        private void OnDestroy() => OrigemFlutuante.Recentrou -= AoRecentrar;

        private void AoRecentrar(Vector3 deslocamento) => posicao += deslocamento;

        private void Update()
        {
            float dt = Time.deltaTime;

            // Outra ferramenta na mão: o gancho volta (com o que tiver pego).
            if (ferramentas != null && ferramentas.Selecionada != "gancho")
            {
                if (estado != Estado.Guardado) Recolher();
                AtualizarVisual();
                return;
            }

            switch (estado)
            {
                case Estado.Guardado:
                    if (Entrada.GanchoApertou && !jogador.Nadando)
                    {
                        estado = Estado.Carregando;
                        forca = 0f;
                    }
                    break;

                case Estado.Carregando:
                    forca = Mathf.Min(1f, forca + dt / tempoCarga);
                    if (!Entrada.GanchoSegurando) Lancar();
                    break;

                case Estado.Voando:
                    velocidade.y += gravidade * dt;
                    posicao += velocidade * dt;
                    float aguaVoo = AlturaAgua(posicao);
                    if (posicao.y <= aguaVoo)
                    {
                        posicao.y = aguaVoo;
                        estado = Estado.NaAgua;
                        Respingos.Em(posicao, 0.6f);
                    }
                    PegarItens();
                    break;

                case Estado.NaAgua:
                    posicao.y = AlturaAgua(posicao);
                    Vector3 paraMao = mao.position - posicao;
                    paraMao.y = 0f;
                    if (paraMao.magnitude > distanciaMaxima)
                    {
                        Recolher();
                        break;
                    }
                    if (Entrada.GanchoSegurando)
                    {
                        if (paraMao.magnitude < 1.6f)
                        {
                            Recolher();
                            break;
                        }
                        posicao += paraMao.normalized * velocidadeRecolher * dt;
                    }
                    PegarItens();
                    break;
            }

            MoverPresos();
            AtualizarVisual();
        }

        private void Lancar()
        {
            Vector3 mira = Assistencia(jogador.Cabeca.forward);
            Vector3 horizontal = new Vector3(mira.x, 0f, mira.z).normalized;
            float elevacao = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(mira.y, -1f, 1f)) * Mathf.Rad2Deg + 15f, -10f, 55f) * Mathf.Deg2Rad;
            Vector3 direcao = horizontal * Mathf.Cos(elevacao) + Vector3.up * Mathf.Sin(elevacao);

            posicao = mao.position;
            velocidade = direcao * Mathf.Lerp(forcaMinima, forcaMaxima, forca);
            estado = Estado.Voando;
        }

        /// <summary>Puxa um pouco a mira para o entulho mais próximo dela.</summary>
        private Vector3 Assistencia(Vector3 mira)
        {
            Vector3 horizontal = new Vector3(mira.x, 0f, mira.z);
            if (horizontal.sqrMagnitude < 0.001f) return mira;

            ItemFlutuante melhor = null;
            float menorAngulo = anguloAssistencia;
            foreach (ItemFlutuante item in ItemFlutuante.Todos)
            {
                if (item.Preso || !item.Boiando) continue;
                Vector3 paraItem = item.transform.position - jogador.Cabeca.position;
                paraItem.y = 0f;
                if (paraItem.magnitude > alcanceAssistencia) continue;
                float angulo = Vector3.Angle(horizontal, paraItem);
                if (angulo < menorAngulo)
                {
                    menorAngulo = angulo;
                    melhor = item;
                }
            }
            if (melhor == null) return mira;

            Vector3 alvo = melhor.transform.position - jogador.Cabeca.position;
            alvo.y = 0f;
            Vector3 novaHorizontal = Vector3.Slerp(horizontal.normalized, alvo.normalized, intensidadeAssistencia) * horizontal.magnitude;
            return new Vector3(novaHorizontal.x, mira.y, novaHorizontal.z).normalized;
        }

        private void PegarItens()
        {
            foreach (ItemFlutuante item in ItemFlutuante.Todos)
            {
                if (item.Preso || !item.Boiando) continue;
                if ((item.transform.position - posicao).sqrMagnitude < raioPegar * raioPegar)
                {
                    item.Preso = true;
                    presos.Add(item);
                }
            }
        }

        private void MoverPresos()
        {
            for (int i = presos.Count - 1; i >= 0; i--)
            {
                if (presos[i] == null || !presos[i].gameObject.activeInHierarchy)
                {
                    presos.RemoveAt(i);
                    continue;
                }
                presos[i].transform.position = posicao + new Vector3(0f, 0.05f + i * 0.12f, 0f);
            }
        }

        private void Recolher()
        {
            Partida partida = Partida.Instancia;
            foreach (ItemFlutuante item in presos)
            {
                if (item == null) continue;
                partida.Coletar(item.Definicao, item.Quantidade);
                item.Devolver(); // volta para o pool
            }
            presos.Clear();
            estado = Estado.Guardado;
        }

        private void AtualizarVisual()
        {
            bool visivel = Fora;
            ponta.gameObject.SetActive(visivel);
            if (!visivel) return;
            ponta.position = posicao;
            corda.SetPosition(0, mao.position);
            corda.SetPosition(1, posicao);
        }

        private static float AlturaAgua(Vector3 ponto)
        {
            return Ondas.Instancia != null ? Ondas.Instancia.AlturaEm(ponto) : 0f;
        }
    }
}
