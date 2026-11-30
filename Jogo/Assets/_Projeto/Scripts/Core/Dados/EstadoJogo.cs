using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>
    /// Tudo que precisa ser lembrado entre uma partida e outra, em dados puros.
    /// É salvo como JSON pelo <see cref="Partida"/>.
    /// </summary>
    [Serializable]
    public class EstadoJogo
    {
        /// <summary>Versão do formato do save (ver ArmazemSave.VersaoAtual e a migração lá).</summary>
        public int versao = 4;
        /// <summary>Segundos de jogo (double: campanhas longas sem perder precisão; save v3).</summary>
        public double tempoDeJogo;
        public float tempoOndas;

        /// <summary>Hora do dia de 0 a 1 (0 = meia-noite, 0,25 = amanhecer, 0,5 = meio-dia, 0,75 = pôr do sol).</summary>
        public float horaDoDia = 0.3f;

        [Header("Jangada")]
        public DadosJangada jangada = new DadosJangada();
        public Vector3 posicaoJangada;
        public float rumoJangada;
        public bool ancorada;

        [Header("Jogador")]
        /// <summary>Só saves até a v3 (mochila sem limite): ao abrir, os itens passam para os espaços e a lista esvazia.</summary>
        public List<PilhaItem> inventario = new List<PilhaItem>();
        public float vida = 100f;
        public float fome = 100f;
        public float sede = 100f;
        public bool jogadorNaJangada = true;
        public Vector3 posicaoJogadorLocal;
        public Vector3 posicaoJogadorMundo;
        public float olharJogador;

        [Header("Cama (ponto de renascer)")]
        public bool temCama;
        public int camaX;
        public int camaZ;
        public int camaAndar;

        [Header("Mundo")]
        // Posições salvas são relativas a esta origem. Ausente em saves antigos = zero.
        public double origemMundoX;
        public double origemMundoZ;
        public bool ilhaPosicionada;
        public Vector3 posicaoIlha;
        public List<string> coletadosNaIlha = new List<string>();
        public bool chegouNaIlha;
        public double proximoAtaqueTubarao = -1d;

        /// <summary>Tempo de jogo em que o tubarão morto volta. Negativo = o tubarão está vivo.</summary>
        public double tubaraoRenasceEm = -1d;

        [Header("Estatísticas (para o teste de aceite)")]
        public int itensColetados;
        public int ataquesRepelidos;

        [Header("Expansão (save v3, GDD seções 22 e 0.2)")]
        /// <summary>Onde o jogador está: "jangada", "mundo" ou o id de uma plataforma (navio). Vazio só em saves v2.</summary>
        public string plataformaJogador = "";
        public DadosProgressao progressao = new DadosProgressao();
        /// <summary>Receitas aprendidas por blueprint (as iniciais não entram aqui).</summary>
        public List<string> receitasConhecidas = new List<string>();
        public List<DadosIlhaTematica> ilhas = new List<DadosIlhaTematica>();
        public DadosEncontros encontros = new DadosEncontros();
        public DadosEquipamento equipamento = new DadosEquipamento();
        /// <summary>Final do jogo (E12, GDD 14): etapa e se já foi resgatado (modo livre).</summary>
        public DadosFinal final = new DadosFinal();

        [Header("Evolução (save v4, Plano-evolucao.md)")]
        /// <summary>Barra (0 a 7) e mochila (8 em diante) do anfitrião, o jogador Id 0 (V1-03).</summary>
        public List<EspacoItem> mochila = new List<EspacoItem>();
        /// <summary>Projetos e peças de puzzle: sem limite de espaço.</summary>
        public List<PilhaItem> bolsaChave = new List<PilhaItem>();
        /// <summary>O que o jogo entregou e ainda espera lugar na mochila.</summary>
        public List<PilhaItem> sobras = new List<PilhaItem>();
        /// <summary>Espaços de mochila ganhos com expansões (0 a 8).</summary>
        public int espacosExtras;
        /// <summary>Amigos do cooperativo (Id 1 a 3). O Id 0 são os campos de sempre, aqui em cima.</summary>
        public List<DadosJogador> outrosJogadores = new List<DadosJogador>();
        /// <summary>V2-01. Ato 0 = ainda não calculado.</summary>
        public DadosCampanha campanha = new DadosCampanha();
        /// <summary>V2-03. Enquanto estiver vazia, vale o <see cref="tubaraoRenasceEm"/> do tubarão comum.</summary>
        public List<DadosTubarao> tubaroes = new List<DadosTubarao>();
        /// <summary>V3-04: "tranquilo", "normal" ou "dificil".</summary>
        public string dificuldade = "normal";
    }

    // ---------- Blocos do save v3 (ainda sem sistema que os use: entram nas fases E2 em diante) ----------
    // JsonUtility não salva null nem dicionário: tudo é classe sempre presente, com listas simples e flags "tem...".

    [Serializable]
    public class DadosProgressao
    {
        public int nivel = 1;
        public int xp;
        public List<string> desbloqueios = new List<string>();
        /// <summary>Receitas que já deram o XP de "primeira vez".</summary>
        public List<string> receitasPremiadas = new List<string>();
        /// <summary>XP ganho por fonte na janela atual do teto anti-grind, e quando a janela começou (tempo de jogo).</summary>
        public List<ContadorXP> xpNaJanela = new List<ContadorXP>();
        public double inicioJanelaXP;
    }

    [Serializable]
    public struct ContadorXP
    {
        public string fonte;
        public int xp;
    }

    [Serializable]
    public class DadosIlhaTematica
    {
        public string id;
        public string bioma;
        /// <summary>Posição absoluta (origem flutuante somada), em double.</summary>
        public double x;
        public double z;
        public bool visitada;
        public List<string> coletados = new List<string>();
        public List<string> puzzlesResolvidos = new List<string>();
        public List<ValorGatilho> gatilhos = new List<ValorGatilho>();
        public List<string> colecionaveis = new List<string>();
    }

    [Serializable]
    public struct ValorGatilho
    {
        public string id;
        public int valor;
    }

    [Serializable]
    public class DadosEncontros
    {
        /// <summary>Contagem regressiva em segundos de jogo (negativo = não agendado).</summary>
        public double proximoAviaoEm = -1d;
        public double proximoPirataEm = -1d;
        /// <summary>M6-02: segundos de jogo desde reviver/desmaiar, desde chegar perto da ilha e desde o último
        /// avião/navio (janelas de respiro). Valor grande = nunca aconteceu (saves antigos começam assim).</summary>
        public double desdeRetorno = 1e9;
        public double desdeChegadaIlha = 1e9;
        public double desdeAviao = 1e9;
        public double desdeNavio = 1e9;
        public bool temNavioAtivo;
        public DadosNavio navio = new DadosNavio();
        public bool temDropAtivo;
        public DadosDrop drop = new DadosDrop();
    }

    [Serializable]
    public class DadosFinal
    {
        /// <summary>Nome de EtapaFinal; a passagem e o resgate não são retomados (voltam a "FarolLigado").</summary>
        public string etapa = "Inativo";
        public bool concluido;
        /// <summary>Depuração e testes: o farol conta como construído e ligado sem a estação.</summary>
        public bool farolForcado;
        /// <summary>A tela do resgate já foi mostrada (não reabre).</summary>
        public bool telaVista;
    }

    [Serializable]
    public class DadosNavio
    {
        public int tier;
        public string estado = "";
        public double x;
        public double z;
        public float rumo;
        public List<float> vidaPontosFracos = new List<float>();
        public List<string> bausSaqueados = new List<string>();
        /// <summary>Tier 2+ (E11): quais atiradores do convés ainda estão vivos, na ordem do prefab.</summary>
        public List<bool> atiradoresVivos = new List<bool>();
        /// <summary>Segundos até ir embora ou afundar (contagem regressiva).</summary>
        public double tempoRestante = -1d;
    }

    [Serializable]
    public class DadosDrop
    {
        public int tier;
        public double x;
        public double z;
        public List<PilhaItem> lootRestante = new List<PilhaItem>();
        public double tempoRestante = -1d;
    }

    [Serializable]
    public class DadosEquipamento
    {
        public string maoAtual = "";
        public string roupa = "";
        public string cabeca = "";
        public string pes = "";
    }

    /// <summary>Contas puras da origem horizontal, sem dependência da cena ou do assembly Jogo.</summary>
    public struct OrigemMundo
    {
        public double x;
        public double z;

        public void Acumular(Vector3 deslocamento)
        {
            // O mundo anda por -D; sua origem absoluta avança por +D. Y não muda.
            x -= deslocamento.x;
            z -= deslocamento.z;
        }

        public void ParaAbsoluta(Vector3 posicao, out double absolutoX, out double absolutoZ)
        {
            absolutoX = x + posicao.x;
            absolutoZ = z + posicao.z;
        }

        public Vector3 ParaUnity(double absolutoX, double absolutoZ, float altura)
        {
            // Subtrai em double ANTES de converter: preserva detalhes perto da origem local.
            return new Vector3((float)(absolutoX - x), altura, (float)(absolutoZ - z));
        }
    }

    /// <summary>Uma quantidade de um item, para salvar o inventário.</summary>
    [Serializable]
    public struct PilhaItem
    {
        public string id;
        public int quantidade;

        public PilhaItem(string id, int quantidade)
        {
            this.id = id;
            this.quantidade = quantidade;
        }
    }
}
