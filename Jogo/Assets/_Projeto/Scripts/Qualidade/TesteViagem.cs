using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Jogo.Core;
using Jogo.Eventos;
using Jogo.Inimigos.Piratas;
using Jogo.Mundo;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace Jogo.Qualidade
{
    /// <summary>Prova M4-03: 10 km, ilha aditiva e cinco encontros completos, depois do aquecimento.</summary>
    [DefaultExecutionOrder(-50)]
    public class TesteViagem : TarefaDePlay
    {
        private const double Distancia = 10000d;
        private const int Ciclos = 5;
        private const long LimiteMemoria = 2L * 1024 * 1024;
        private const float LimiteLocal = 1100f, PassoMaximo = 50f, ToleranciaPosicao = 0.005f;
        private static readonly Vector3 Direcao = new Vector3(-0.6f, 0f, 0.8f);
        private static readonly Vector3 Sonda = new Vector3(3.25f, 0f, -7.5f);
        private const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic;
        // A prova usa os despawns reais sem abrir uma API de depuração nos arquivos de outras tarefas.
        private static readonly FieldInfo ConfigNavioCampo = typeof(NavioPirata).GetField("config", Privado);
        private static readonly MethodInfo EncerrarNavio = typeof(NavioPirata).GetMethod("Encerrar", Privado);
        private static readonly MethodInfo EncerrarDrop = typeof(SupplyDrop).GetMethod("Encerrar", Privado);
        private static readonly FieldInfo DistanciaAviao = typeof(Aviao).GetField("distanciaPercorrida", Privado);
        private static readonly FieldInfo UsaSave = typeof(Partida).GetField("usarSave", Privado);

        private struct PosicaoConferida
        {
            public Transform alvo;
            public Vector3 antes;
        }
        private struct CampoConferido
        {
            public Component alvo;
            public FieldInfo campo;
            public Vector3 antes;
            public bool desloca;
        }
        private struct RastroConferido
        {
            public TrailRenderer alvo;
            public int indice;
            public Vector3 antes;
        }
        private readonly List<GameObject> raizes = new List<GameObject>(1024);
        private readonly List<GameObject> raizesIlha = new List<GameObject>(32);
        private readonly List<Transform> filhos = new List<Transform>(1024);
        private readonly List<PosicaoConferida> posicoes = new List<PosicaoConferida>(2048);
        private readonly List<CampoConferido> campos = new List<CampoConferido>(16);
        private readonly List<TrailRenderer> rastros = new List<TrailRenderer>(32);
        private readonly List<RastroConferido> pontosRastro = new List<RastroConferido>(2048);
        private Partida partida;
        private Ondas ondas;
        private CharacterController controlador;
        private Balanceamento ajustes;
        private SistemaIlhas ilhas;
        private RaizIlha ilha;
        private DiretorEncontros diretor;
        private NavioPirata navio;
        private Aviao aviao;
        private SupplyDrop drop;
        private BalaCanhaoPirata bala;
        private Vector3 derivaAnterior, jogadorLocal, jogadorAntes;
        private bool ancoradaAntes, ilhasLigadasAntes, configurou, ilhasConfiguradas;
        private bool ativo, concluiu, controladorAntes, conjuntoAntes;
        private string falha;
        private double inicioX, inicioZ, percorrido, fimTrecho, sondaX, sondaZ;
        private float alturaAntes, tempoAntes, maiorErroAgua, maiorErroPosicao, maiorDistanciaLocal;
        private int recentralizacoes, recentralizacoesComConjunto, errosPosicao, errosLog, excecoes, ciclosFeitos;
        private int verificacoesPosicao, verificacoesCampos, verificacoesRastro, provasPool;
        private float inicioReal;
        private long memoriaInicial, memoriaFinal, gerenciadaInicial, gerenciadaFinal;
        private bool mediuMemoria;
        private readonly long[] memoriaPorCiclo = new long[Ciclos];

        private void Awake()
        {
            Application.logMessageReceived += AoReceberLog;
            OrigemFlutuante.AntesDeRecentrar += AntesDeRecentrar;
            // Depois de TODOS os inscritos, independentemente da ordem em que os encontros nasceram.
            OrigemFlutuante.DepoisDeRecentrar += AoRecentrar;
            inicioReal = Time.realtimeSinceStartup;
        }

        private IEnumerator Start()
        {
            yield return null;
            yield return null;
            yield return null;
            yield return new WaitForSeconds(1f);
            if (concluiu) yield break;
            partida = Partida.Instancia;
            ondas = Ondas.Instancia;
            ajustes = Balanceamento.Atual;
            ilhas = SistemaIlhas.Instancia;
            diretor = DiretorEncontros.Instancia;
            if (partida == null || ondas == null || OrigemFlutuante.Instancia == null ||
                partida.Jangada == null || partida.Jogador == null || partida.Flutuacao == null ||
                ilhas == null || diretor == null)
            { Concluir(false, "faltam componentes da partida, ilhas ou encontros"); yield break; }
            if (UsaSave == null || (bool)UsaSave.GetValue(partida))
            { Concluir(false, "execute na cena de estresse, com Partida.usarSave desligado"); yield break; }
            if (ConfigNavioCampo == null || EncerrarNavio == null || EncerrarDrop == null || DistanciaAviao == null)
            { Concluir(false, "a API interna dos encontros mudou; atualizar as sondas da prova"); yield break; }
            if (ajustes.limiteOrigemFlutuante <= 0f || ajustes.limiteOrigemFlutuante > 1000f ||
                ajustes.velocidadeTesteViagem <= 0f || ondas.AmplitudeTotal <= 0f || !partida.Jogador.NaJangada)
            { Concluir(false, "exige limite até 1000 m, velocidade positiva, ondas e jogador na jangada"); yield break; }
            controlador = ((Jogo.Jogador.JogadorControle)partida.Jogador).GetComponent<CharacterController>();
            if (controlador == null) { Concluir(false, "falta CharacterController"); yield break; }
            derivaAnterior = partida.Flutuacao.Deriva;
            ancoradaAntes = partida.Flutuacao.Ancorada;
            configurou = true;
            PararViagem();
            jogadorLocal = partida.Jangada.transform.InverseTransformPoint(partida.Jogador.transform.position);

            if (!ilhas.TrazerParaPerto("savana"))
            { Concluir(false, "não foi possível solicitar a ilha aditiva Savana"); yield break; }
            float prazo = Time.realtimeSinceStartup + 40f;
            while (!SistemaIlhas.IlhaPronta && Time.realtimeSinceStartup < prazo && !concluiu) yield return null;
            if (concluiu) yield break;
            ilha = FindAnyObjectByType<RaizIlha>();
            if (!SistemaIlhas.IlhaPronta || ilha == null || ilha.gameObject.scene == partida.gameObject.scene)
            { Concluir(false, "a ilha aditiva não terminou de carregar"); yield break; }
            ilhasLigadasAntes = ilhas.enabled;
            ilhasConfiguradas = true;
            ilhas.enabled = false; // mantém o mesmo cenário carregado nos 10 km; raízes e conteúdo continuam ativos
            Debug.Log("[TesteViagem] Ilha aditiva pronta; descarga por distância suspensa somente nesta prova. " +
                "Navio mantém movimento, com limite de desistência ampliado somente na instância do teste.");

            yield return ProvarPool();
            if (concluiu || falha != null) yield break;
            // Um encontro fora da medição aquece prefabs, materiais, efeitos e caches de componentes.
            if (!CriarConjunto()) { Concluir(false, "não foi possível criar o conjunto de aquecimento"); yield break; }
            yield return new WaitForSeconds(2f);
            EncerrarConjunto();
            yield return AguardarLimpeza();
            if (concluiu) yield break;
            MedirMemoria(out memoriaInicial, out gerenciadaInicial);
            mediuMemoria = true;
            OrigemFlutuante.Origem.ParaAbsoluta(partida.Jangada.transform.position, out inicioX, out inicioZ);
            Debug.Log($"[TesteViagem] Base aquecida: total_alocado={memoriaInicial} B; gerenciada={gerenciadaInicial} B. " +
                "Início dos 10.000 m e cinco ciclos medidos (navio tier 2, avião, drop e ilha).");

            for (int ciclo = 1; ciclo <= Ciclos && !concluiu; ciclo++)
            {
                if (!CriarConjunto()) { Concluir(false, "faltou navio/avião/drop no início do ciclo"); yield break; }
                int recentrosAntes = recentralizacoesComConjunto;
                fimTrecho = Distancia * ciclo / Ciclos;
                partida.Flutuacao.Ancorada = false;
                ativo = true;
                while (ativo && !concluiu) yield return null;
                if (concluiu) yield break;
                if (recentralizacoesComConjunto == recentrosAntes)
                { Concluir(false, "ciclo sem recentralização com todos os encontros ativos"); yield break; }
                EncerrarConjunto();
                yield return AguardarLimpeza();
                if (concluiu) yield break;
                ciclosFeitos++;
                MedirMemoria(out memoriaFinal, out gerenciadaFinal);
                memoriaPorCiclo[ciclo - 1] = memoriaFinal;
                Debug.Log($"[TesteViagem] Ciclo {ciclo}/{Ciclos}: distância={percorrido:0.000} m; " +
                    $"total_alocado={memoriaFinal} B; delta_total={memoriaFinal - memoriaInicial} B; " +
                    $"gerenciada={gerenciadaFinal} B; delta_gerenciada={gerenciadaFinal - gerenciadaInicial} B; " +
                    $"erros_posicao={errosPosicao}; erros_log={errosLog}; excecoes={excecoes}.");
            }
            if (!concluiu) ConcluirViagem();
        }

        private bool CriarConjunto()
        {
            diretor.ForcarNavioAgora(2);
            diretor.ForcarAviaoAgora();
            navio = diretor.NavioAtivo;
            aviao = FindAnyObjectByType<Aviao>();
            if (navio == null || navio.Tier != 2 || aviao == null) return false;
            var config = (ConfigNavio)ConfigNavioCampo.GetValue(navio);
            config.distanciaDesistencia = (float)Distancia * 2f;
            config.tempoAvisoAvistado = 0f;
            ConfigNavioCampo.SetValue(navio, config);
            // Abre a janela real do sinalizador sem esperar o voo chegar da neblina.
            aviao.Iniciar(partida.Jangada.transform.position, Vector3.forward, 80f);
            aviao.transform.position += Vector3.forward * (aviao.percurso * 0.5f);
            DistanciaAviao.SetValue(aviao, aviao.percurso * 0.5f);
            Sinalizador.Disparar(partida.Jangada.transform.position, Vector3.up);
            drop = FindAnyObjectByType<SupplyDrop>();
            if (drop == null || !drop.Ativo) return false;
            PrepararBala();
            campos.Clear();
            AdicionarCampo(navio, "posicaoPlano", true);
            AdicionarCampo(navio.GetComponent<CorpoFlutuante>(), "posicaoPlano", true);
            AdicionarCampo(aviao, "pontoRota", true);
            AdicionarCampo(aviao, "centroCirculo", true);
            AdicionarCampo(aviao, "direcao", false);
            if (bala != null) AdicionarCampo(bala, "origem", true);
            return falha == null;
        }

        private void PrepararBala()
        {
            if (bala != null && bala.isActiveAndEnabled) PoolPiratas.DevolverBala(bala);
            bala = PoolPiratas.PegarBala();
            if (bala == null) { falha = "não foi possível criar a bala de canhão"; return; }
            Vector3 ponto = partida.Jangada.transform.position + Vector3.right * 500f;
            // Cai fora da jangada, sem dano; ainda usa o arco, o impacto e os efeitos reais.
            bala.Disparar(ponto + Vector3.up * 30f, ponto, 8f, 9.81f, 0f, 0f, 0.5f);
        }

        private void AdicionarCampo(Component alvo, string nome, bool desloca)
        {
            FieldInfo campo = alvo != null ? alvo.GetType().GetField(nome, Privado) : null;
            if (campo == null) { falha = "falta campo da sonda: " + nome; return; }
            campos.Add(new CampoConferido { alvo = alvo, campo = campo, desloca = desloca });
        }

        private void EncerrarConjunto()
        {
            if (navio != null && !navio.Encerrado) EncerrarNavio.Invoke(navio, null);
            if (drop != null && drop.Ativo) EncerrarDrop.Invoke(drop, null);
            if (aviao != null && aviao.isActiveAndEnabled) DistanciaAviao.SetValue(aviao, aviao.percurso);
            if (bala != null && bala.isActiveAndEnabled) PoolPiratas.DevolverBala(bala);
            campos.Clear();
            posicoes.Clear();
            pontosRastro.Clear();
            navio = null;
            drop = null;
            aviao = null;
            bala = null;
        }

        private IEnumerator AguardarLimpeza()
        {
            // Mesma janela antes da base e de cada amostra; não descarrega recursos para mascarar retenção.
            yield return new WaitForSeconds(5f);
            yield return null;
            yield return null;
            if (diretor.NavioAtivo != null || FindAnyObjectByType<SupplyDrop>() != null || FindAnyObjectByType<Aviao>() != null)
                falha = "um encontro continuou ativo depois do despawn";
        }

        private static void MedirMemoria(out long total, out long gerenciada)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            gerenciada = GC.GetTotalMemory(true);
            total = Profiler.GetTotalAllocatedMemoryLong(); // memória usada, não reservada; inclui objetos nativos
        }

        private IEnumerator ProvarPool()
        {
            var pool = new PoolObjetos("Pool prova M4-03", 3, 2);
            var primeiro = new GameObject("Prova devolução duplicada");
            pool.Devolver("a", primeiro);
            pool.Devolver("a", primeiro);
            if (pool.Livres("a") != 1) { falha = "pool aceitou devolução duplicada"; yield break; }
            provasPool++;
            GameObject retirado = pool.TentarPegar("a");
            retirado.SetActive(false);
            yield return null;
            GameObject recuperado = pool.TentarPegar("a"); // também processa OnDisable pendente
            if (recuperado != retirado) { falha = "pool perdeu objeto desligado externamente"; yield break; }
            provasPool++;
            pool.Devolver("a", recuperado);
            pool.Devolver("a", new GameObject("Prova limite por chave"));
            pool.Devolver("a", new GameObject("Excesso por chave"));
            pool.Devolver("b", new GameObject("Prova limite total"));
            pool.Devolver("c", new GameObject("Excesso total"));
            if (pool.Livres("a") != 2 || pool.TotalLivres != 3 || pool.Descartados != 2)
            { falha = "pool excedeu capacidade por chave/total"; yield break; }
            provasPool += 2;
            Debug.Log($"[TesteViagem] Pool: provas={provasPool}; livres={pool.TotalLivres}/3; " +
                $"chave_a={pool.Livres("a")}/2; descartados={pool.Descartados}; duplicação e OnDisable conferidos.");
            Destroy(primeiro.transform.parent.gameObject);
            yield return null;
        }

        private void Update()
        {
            if (concluiu) return;
            if (falha != null) { Concluir(false, falha); return; }
            if (Time.realtimeSinceStartup - inicioReal > 280f)
            { Concluir(false, "tempo esgotado antes de completar a prova"); return; }
            if (!ativo) return;
            if (!ConjuntoAtivo()) { Concluir(false, "um encontro ou a ilha deixou de estar ativo durante a viagem"); return; }
            if (percorrido >= fimTrecho - 0.005d) { PararViagem(); return; }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float passo = Mathf.Min(PassoMaximo, (float)(fimTrecho - percorrido));
            float velocidade = Mathf.Min(ajustes.velocidadeTesteViagem, passo / dt);
            partida.Flutuacao.Deriva = Direcao * velocidade - partida.Jangada.ImpulsoVelas;
        }

        private bool ConjuntoAtivo() => ilha != null && ilha.isActiveAndEnabled && ilha.gameObject.scene.isLoaded &&
            navio != null && navio.isActiveAndEnabled && !navio.Encerrado &&
            aviao != null && aviao.isActiveAndEnabled && !aviao.Terminou && drop != null && drop.Ativo;

        private void PararViagem()
        {
            ativo = false;
            partida.Flutuacao.Deriva = Vector3.zero;
            partida.Flutuacao.Ancorada = true;
        }

        private void LateUpdate()
        {
            if (!ativo) return;
            Vector3 posicao = partida.Jangada.transform.position;
            OrigemFlutuante.Origem.ParaAbsoluta(posicao, out double x, out double z);
            percorrido = (x - inicioX) * Direcao.x + (z - inicioZ) * Direcao.z;
            float distancia = new Vector2(posicao.x, posicao.z).magnitude;
            maiorDistanciaLocal = Mathf.Max(maiorDistanciaLocal, distancia);
            if (!Finito(distancia) || distancia > LimiteLocal)
                ErroPosicao("a jangada excedeu 1,1 km da origem local ou tem posição inválida");
            ConferirJogador();
        }

        private void ConferirJogador()
        {
            Vector3 local = partida.Jangada.transform.InverseTransformPoint(partida.Jogador.transform.position);
            if (!partida.Jogador.NaJangada || !Finito(local.sqrMagnitude) ||
                (local - jogadorLocal).sqrMagnitude > ajustes.toleranciaJogadorTesteViagem * ajustes.toleranciaJogadorTesteViagem)
                ErroPosicao("o jogador saiu da jangada ou deslizou em relação ao piso");
        }

        private void AntesDeRecentrar(Vector3 deslocamento)
        {
            if (!ativo) return;
            conjuntoAntes = ConjuntoAtivo();
            Vector3 ponto = partida.Jangada.transform.position + Sonda;
            OrigemFlutuante.Origem.ParaAbsoluta(ponto, out sondaX, out sondaZ);
            alturaAntes = ondas.AlturaEm(ponto);
            tempoAntes = ondas.Tempo;
            jogadorAntes = partida.Jogador.transform.position;
            controladorAntes = controlador.enabled;
            partida.gameObject.scene.GetRootGameObjects(raizes);
            ilha.gameObject.scene.GetRootGameObjects(raizesIlha);
            posicoes.Clear();
            pontosRastro.Clear();
            for (int i = 0; i < raizes.Count; i++) CapturarHierarquia(raizes[i], false);
            // Confere todas as raízes da cena aditiva, inclusive filhos com posições mundiais.
            for (int i = 0; i < raizesIlha.Count; i++) CapturarHierarquia(raizesIlha[i], true);
            CapturarHierarquia(navio.gameObject, true);
            CapturarHierarquia(aviao.gameObject, true);
            CapturarHierarquia(drop.gameObject, true);
            if (bala != null && bala.isActiveAndEnabled) CapturarHierarquia(bala.gameObject, true);
            for (int i = 0; i < campos.Count; i++)
            {
                CampoConferido c = campos[i];
                if (c.alvo == null || !c.alvo.gameObject.activeInHierarchy) continue;
                c.antes = (Vector3)c.campo.GetValue(c.alvo);
                campos[i] = c;
            }
        }

        private void CapturarHierarquia(GameObject objeto, bool incluirFilhos)
        {
            if (incluirFilhos)
            {
                objeto.GetComponentsInChildren(true, filhos);
                for (int i = 0; i < filhos.Count; i++)
                    posicoes.Add(new PosicaoConferida { alvo = filhos[i], antes = filhos[i].position });
            }
            else posicoes.Add(new PosicaoConferida { alvo = objeto.transform, antes = objeto.transform.position });
            objeto.GetComponentsInChildren(true, rastros);
            for (int i = 0; i < rastros.Count; i++)
                for (int j = 0; j < rastros[i].positionCount; j++)
                    pontosRastro.Add(new RastroConferido { alvo = rastros[i], indice = j, antes = rastros[i].GetPosition(j) });
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            if (!ativo) return;
            recentralizacoes++;
            if (conjuntoAntes && ConjuntoAtivo()) recentralizacoesComConjunto++;
            else ErroPosicao("conjunto incompleto na recentralização");
            Vector3 ponto = OrigemFlutuante.Origem.ParaUnity(sondaX, sondaZ, 0f);
            float erro = Mathf.Abs(ondas.AlturaEm(ponto) - alturaAntes);
            maiorErroAgua = Mathf.Max(maiorErroAgua, erro);
            if (!Finito(erro) || erro > ajustes.toleranciaAguaTesteViagem || ondas.Tempo != tempoAntes)
                ErroPosicao("a água mudou no mesmo ponto absoluto durante a recentralização");
            for (int i = 0; i < posicoes.Count; i++)
            {
                var p = posicoes[i];
                if (p.alvo == null) ErroPosicao("objeto desapareceu ao recentrar");
                else ConferirPosicao(p.alvo.position, p.antes + deslocamento, p.alvo.name);
            }
            for (int i = 0; i < campos.Count; i++)
            {
                var c = campos[i];
                if (c.alvo == null || !c.alvo.gameObject.activeInHierarchy) continue;
                ConferirPosicao((Vector3)c.campo.GetValue(c.alvo), c.antes + (c.desloca ? deslocamento : Vector3.zero), c.campo.Name);
                verificacoesCampos++;
            }
            for (int i = 0; i < pontosRastro.Count; i++)
            {
                var p = pontosRastro[i];
                if (p.alvo == null || p.indice >= p.alvo.positionCount) ErroPosicao("rastro perdeu pontos ao recentrar");
                else ConferirPosicao(p.alvo.GetPosition(p.indice), p.antes + deslocamento, "rastro");
                verificacoesRastro++;
            }
            ConferirPosicao(partida.Jogador.transform.position, jogadorAntes + deslocamento, "jogador");
            if (controlador.enabled != controladorAntes) ErroPosicao("CharacterController mudou incorretamente");
            Vector3 j = partida.Jangada.transform.position;
            ConferirPosicao(new Vector3(j.x, 0f, j.z), Vector3.zero, "centro da jangada");
            Vector4 shader = Shader.GetGlobalVector("_OrigemMundo");
            if (shader.x != (float)OrigemFlutuante.Origem.x || shader.z != (float)OrigemFlutuante.Origem.z)
                ErroPosicao("origem do shader divergiu da física");
            ConferirJogador();
            Debug.Log($"[TesteViagem] Recentralização {recentralizacoes}: conjunto={conjuntoAntes}; " +
                $"posicoes={posicoes.Count}; campos={campos.Count}; pontos_rastro={pontosRastro.Count}; " +
                $"erro_agua={erro:0.000000} m; maior_erro_posicao={maiorErroPosicao:0.000000} m.");
        }

        private void ConferirPosicao(Vector3 atual, Vector3 esperado, string nome)
        {
            verificacoesPosicao++;
            float erro = Vector3.Distance(atual, esperado);
            if (Finito(erro)) maiorErroPosicao = Mathf.Max(maiorErroPosicao, erro);
            if (!Finito(erro) || erro > ToleranciaPosicao) ErroPosicao("posição incorreta: " + nome);
        }
        private static bool Finito(float valor) => !float.IsNaN(valor) && !float.IsInfinity(valor);
        private void ErroPosicao(string mensagem) { errosPosicao++; if (falha == null) falha = mensagem; }

        private void AoReceberLog(string mensagem, string pilha, LogType tipo)
        {
            if (concluiu) return;
            if (tipo == LogType.Exception) excecoes++;
            if (tipo == LogType.Error || tipo == LogType.Assert) errosLog++;
            if (tipo == LogType.Exception || tipo == LogType.Error || tipo == LogType.Assert)
                if (falha == null) falha = mensagem;
        }

        private void ConcluirViagem()
        {
            bool passou = falha == null && percorrido >= Distancia - 0.005d && recentralizacoes >= 9 &&
                recentralizacoesComConjunto == recentralizacoes && ciclosFeitos == Ciclos && provasPool == 4 &&
                errosPosicao == 0 && errosLog == 0 && excecoes == 0 && verificacoesCampos > 0 && verificacoesRastro > 0 &&
                mediuMemoria && memoriaInicial > 0 && memoriaFinal > 0 &&
                memoriaFinal - memoriaInicial <= LimiteMemoria && gerenciadaFinal - gerenciadaInicial <= LimiteMemoria;
            Concluir(passou, passou ? "critérios M4-03 atendidos nesta execução" : "critérios M4-03 não atendidos; conferir os números");
        }

        private void Concluir(bool deuCerto, string mensagem)
        {
            if (concluiu) return;
            concluiu = true;
            ativo = false;
            Restaurar();
            string relatorio = $"{mensagem}; distancia={percorrido:0.000} m; recentralizacoes={recentralizacoes}; " +
                $"com_conjunto={recentralizacoesComConjunto}; ciclos={ciclosFeitos}/{Ciclos}; " +
                $"erros_posicao={errosPosicao}; erros_log={errosLog}; excecoes={excecoes}; " +
                $"posicoes_conferidas={verificacoesPosicao}; campos_conferidos={verificacoesCampos}; rastros_conferidos={verificacoesRastro}; " +
                $"maior_erro_posicao={maiorErroPosicao:0.000000} m; maior_erro_agua={maiorErroAgua:0.000000} m; " +
                $"maior_distancia_local={maiorDistanciaLocal:0.000} m; memoria_medida={mediuMemoria}; " +
                $"memoria_inicial={memoriaInicial} B; memoria_final={memoriaFinal} B; delta_total={memoriaFinal - memoriaInicial} B; " +
                $"gerenciada_inicial={gerenciadaInicial} B; gerenciada_final={gerenciadaFinal} B; " +
                $"delta_gerenciada={gerenciadaFinal - gerenciadaInicial} B; limite={LimiteMemoria} B; provas_pool={provasPool}.";
            if (deuCerto) Debug.Log("[TesteViagem] OK: " + relatorio);
            else Debug.LogError("[TesteViagem] FALHOU: " + relatorio);
            Terminar(deuCerto, relatorio);
        }

        private void Restaurar()
        {
            if (ilhasConfiguradas && ilhas != null) ilhas.enabled = ilhasLigadasAntes;
            ilhasConfiguradas = false;
            if (!configurou || partida == null || partida.Flutuacao == null) return;
            partida.Flutuacao.Deriva = derivaAnterior;
            partida.Flutuacao.Ancorada = ancoradaAntes;
            configurou = false;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= AoReceberLog;
            OrigemFlutuante.AntesDeRecentrar -= AntesDeRecentrar;
            OrigemFlutuante.DepoisDeRecentrar -= AoRecentrar;
            Restaurar();
        }
    }
}
