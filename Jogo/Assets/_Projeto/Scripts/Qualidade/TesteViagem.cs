using System.Collections;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jogo.Qualidade
{
    /// <summary>Viaja 10 km pela flutuação normal, em passos curtos, sem teleportar o jogador.</summary>
    [DefaultExecutionOrder(-50)] // prepara a correnteza depois das ondas e antes da flutuação.
    public class TesteViagem : TarefaDePlay
    {
        private const double Distancia = 10000d;
        private const float LimiteLocal = 1100f;
        private const float PassoMaximo = 50f;
        private static readonly Vector3 Direcao = new Vector3(-0.6f, 0f, 0.8f);
        private static readonly Vector3 Sonda = new Vector3(3.25f, 0f, -7.5f);
        private readonly List<GameObject> raizes = new List<GameObject>(1024);
        private readonly List<Vector3> posicoes = new List<Vector3>(1024);
        private Partida partida;
        private Ondas ondas;
        private CharacterController controlador;
        private Balanceamento ajustes;
        private Vector3 derivaAnterior;
        private bool ancoradaAntes;
        private bool ativo;
        private bool concluiu;
        private bool configurou;
        private string falha;
        private double inicioX;
        private double inicioZ;
        private double percorrido;
        private double sondaX;
        private double sondaZ;
        private Vector3 jogadorLocal;
        private Vector3 jogadorAntes;
        private float alturaAntes;
        private float tempoAntes;
        private float maiorErroAgua;
        private float maiorDistanciaLocal;
        private bool controladorAntes;
        private int recentralizacoes;
        private float inicioReal;

        private void Awake()
        {
            Application.logMessageReceived += AoReceberLog;
            OrigemFlutuante.AntesDeRecentrar += AntesDeRecentrar;
            OrigemFlutuante.Recentrou += AoRecentrar;
            inicioReal = Time.realtimeSinceStartup;
        }

        private IEnumerator Start()
        {
            // Partida e CenaEstresse usam corrotinas para montar a jangada e colocar o jogador.
            yield return null;
            yield return null;
            yield return null;
            yield return new WaitForSeconds(1f); // deixa os pés assentarem após o Teleportar da Partida.
            if (concluiu) yield break;
            partida = Partida.Instancia;
            ondas = Ondas.Instancia;
            ajustes = Balanceamento.Atual;
            if (partida == null || ondas == null || OrigemFlutuante.Instancia == null ||
                partida.Jangada == null || partida.Jogador == null || partida.Flutuacao == null)
            {
                Concluir(false, "faltam os componentes da partida");
                yield break;
            }
            if (ajustes.limiteOrigemFlutuante <= 0f || ajustes.limiteOrigemFlutuante > 1000f ||
                ajustes.velocidadeTesteViagem <= 0f || ondas.AmplitudeTotal <= 0f)
            {
                Concluir(false, "o teste exige limite de até 1000 m, velocidade positiva e ondas ativas");
                yield break;
            }
            if (!partida.Jogador.NaJangada)
            {
                Concluir(false, "o jogador não começou na jangada");
                yield break;
            }
            controlador = partida.Jogador.GetComponent<CharacterController>();
            jogadorLocal = partida.Jangada.transform.InverseTransformPoint(partida.Jogador.transform.position);
            OrigemFlutuante.Origem.ParaAbsoluta(partida.Jangada.transform.position, out inicioX, out inicioZ);
            derivaAnterior = partida.Flutuacao.Deriva;
            ancoradaAntes = partida.Flutuacao.Ancorada;
            configurou = true;
            partida.Flutuacao.Ancorada = false;
            ativo = true;
            Debug.Log("[TesteViagem] Início: 10 km, com ondas, jogador e origem flutuante ativos.");
        }

        private void Update()
        {
            if (concluiu) return;
            if (falha != null) { Concluir(false, falha); return; }
            if (Time.realtimeSinceStartup - inicioReal > 280f)
            {
                Concluir(false, "tempo esgotado antes de completar a viagem");
                return;
            }
            if (!ativo) return;
            if (percorrido >= Distancia - 0.005d)
            {
                ConcluirViagem();
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float passo = Mathf.Min(PassoMaximo, (float)(Distancia - percorrido));
            float velocidade = Mathf.Min(ajustes.velocidadeTesteViagem, passo / dt);
            // Compensa as velas sem desligar a lógica que move e faz a jangada boiar.
            partida.Flutuacao.Deriva = Direcao * velocidade - partida.Jangada.ImpulsoVelas;
        }

        private void LateUpdate()
        {
            if (!ativo) return;
            Vector3 posicao = partida.Jangada.transform.position;
            OrigemFlutuante.Origem.ParaAbsoluta(posicao, out double x, out double z);
            percorrido = (x - inicioX) * Direcao.x + (z - inicioZ) * Direcao.z;
            float distancia = new Vector2(posicao.x, posicao.z).magnitude;
            maiorDistanciaLocal = Mathf.Max(maiorDistanciaLocal, distancia);
            if (float.IsNaN(distancia) || distancia > LimiteLocal)
                falha = "a jangada passou de 1,1 km da origem local ou teve posição inválida";
            ConferirJogador();
        }

        private void ConferirJogador()
        {
            Vector3 local = partida.Jangada.transform.InverseTransformPoint(partida.Jogador.transform.position);
            if (!partida.Jogador.NaJangada || (local - jogadorLocal).sqrMagnitude >
                ajustes.toleranciaJogadorTesteViagem * ajustes.toleranciaJogadorTesteViagem)
                falha = "o jogador saiu da jangada ou deslizou em relação ao piso";
        }

        private void AntesDeRecentrar(Vector3 deslocamento)
        {
            if (!ativo) return;
            Vector3 ponto = partida.Jangada.transform.position + Sonda;
            OrigemFlutuante.Origem.ParaAbsoluta(ponto, out sondaX, out sondaZ);
            alturaAntes = ondas.AlturaEm(ponto);
            tempoAntes = ondas.Tempo;
            jogadorAntes = partida.Jogador.transform.position;
            controladorAntes = controlador.enabled;
            SceneManager.GetActiveScene().GetRootGameObjects(raizes);
            posicoes.Clear();
            for (int i = 0; i < raizes.Count; i++) posicoes.Add(raizes[i].transform.position);
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            if (!ativo) return;
            recentralizacoes++;
            Vector3 ponto = OrigemFlutuante.Origem.ParaUnity(sondaX, sondaZ, 0f);
            float erro = Mathf.Abs(ondas.AlturaEm(ponto) - alturaAntes);
            maiorErroAgua = Mathf.Max(maiorErroAgua, erro);
            if (float.IsNaN(erro) || erro > ajustes.toleranciaAguaTesteViagem || ondas.Tempo != tempoAntes)
                falha = "a água mudou no mesmo ponto absoluto durante a recentralização";
            for (int i = 0; i < raizes.Count; i++)
            {
                if (raizes[i] == null || (raizes[i].transform.position - (posicoes[i] + deslocamento)).sqrMagnitude > 0.000001f)
                    falha = "uma raiz da cena não acompanhou exatamente o deslocamento";
            }
            if ((partida.Jogador.transform.position - (jogadorAntes + deslocamento)).sqrMagnitude > 0.000001f ||
                controlador.enabled != controladorAntes)
                falha = "o jogador ou seu CharacterController mudou incorretamente ao recentrar";
            Vector3 posicao = partida.Jangada.transform.position;
            if (posicao.x * posicao.x + posicao.z * posicao.z > 0.000001f)
                falha = "a jangada não voltou ao centro";
            Vector4 origemShader = Shader.GetGlobalVector("_OrigemMundo");
            if (origemShader.x != (float)OrigemFlutuante.Origem.x || origemShader.z != (float)OrigemFlutuante.Origem.z)
                falha = "a origem do shader não acompanhou a origem da física";
            ConferirJogador();
            Debug.Log($"[TesteViagem] Recentralização {recentralizacoes}: erro da água {erro:0.000000} m; {raizes.Count} raízes conferidas.");
        }

        private void AoReceberLog(string mensagem, string pilha, LogType tipo)
        {
            if (!concluiu && (tipo == LogType.Exception || tipo == LogType.Error || tipo == LogType.Assert))
                falha = mensagem;
        }

        private void Concluir(bool deuCerto, string mensagem)
        {
            if (concluiu) return;
            concluiu = true;
            ativo = false;
            RestaurarMovimento();
            if (deuCerto) Debug.Log("[TesteViagem] OK: " + mensagem);
            else Debug.LogError("[TesteViagem] FALHOU: " + mensagem);
            Terminar(deuCerto, mensagem);
        }

        private void ConcluirViagem()
        {
            if (recentralizacoes < 9)
            {
                Concluir(false, "menos de nove recentralizações durante os 10 km");
                return;
            }
            Concluir(true, $"{percorrido:0.000} m; {recentralizacoes} recentralizações; " +
                $"maior distância local {maiorDistanciaLocal:0.000} m; " +
                $"maior salto da água {maiorErroAgua:0.000000} m; jogador sobre a jangada; sem exceções");
        }

        private void RestaurarMovimento()
        {
            if (!configurou || partida == null || partida.Flutuacao == null) return;
            partida.Flutuacao.Deriva = derivaAnterior;
            partida.Flutuacao.Ancorada = ancoradaAntes;
            configurou = false;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= AoReceberLog;
            OrigemFlutuante.AntesDeRecentrar -= AntesDeRecentrar;
            OrigemFlutuante.Recentrou -= AoRecentrar;
            RestaurarMovimento();
        }
    }
}
