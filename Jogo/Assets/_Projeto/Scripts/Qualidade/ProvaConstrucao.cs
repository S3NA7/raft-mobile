using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.Mundo;
using Unity.Profiling;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// V1-02: prova da construção 3D no jogo. Monta a casa 12×12×3 pelas regras, mede o desenho, sobe a escada e a escada
    /// de mão andando de verdade (com ondas), testa parede, porta e teto, confere 0 B de lixo com o fantasma na tela e
    /// derruba um pilar conferindo que 100% do material volta. As fotos ficam em Capturas\construcao.
    /// Roda por ferramentas\provar-construcao.ps1. Relatório em Logs\prova-construcao.txt.
    /// </summary>
    [DefaultExecutionOrder(10)] // depois da EntradaJogador (-150), antes do JogadorControle (50)
    public class ProvaConstrucao : TarefaDePlay
    {
        private readonly StringBuilder relatorio = new StringBuilder();
        private bool tudo = true;
        private Vector2 mover;
        private bool pular;
        private Jangada jangada;
        private JogadorControle jogador;
        private Camera cameraFoto;
        private RenderTexture texturaFoto;
        private string pastaFotos;

        private void Update()
        {
            if (mover != Vector2.zero) Entrada.Mover = mover;
            if (pular) Entrada.Pular = true; // depois da EntradaJogador, que limpa o botão todo quadro
        }

        private void Conferir(bool ok, string linha)
        {
            tudo &= ok;
            relatorio.AppendLine($"{linha} → {(ok ? "OK" : "FALHOU")}");
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(2f);
            relatorio.AppendLine($"Prova da construção 3D (V1-02) — {System.DateTime.Now:dd/MM/yyyy HH:mm}");
            Partida partida = Partida.Instancia;
            jogador = partida != null ? partida.Jogador as JogadorControle : null;
            jangada = partida != null ? partida.Jangada : null;
            if (jogador == null || jangada == null) { Fim("faltou Partida, Jogador ou Jangada"); yield break; }
            partida.Invencivel = true;
            partida.Estado.horaDoDia = 0.42f;
            FlutuacaoJangada flutuacao = jangada.GetComponent<FlutuacaoJangada>();
            if (flutuacao != null) flutuacao.Ancorada = true;
            foreach (Transform filho in jangada.transform) // andares provisórios da cena de estresse
                if (filho.name.StartsWith("Andar provisório")) filho.gameObject.SetActive(false);

            pastaFotos = Path.Combine(PastaCapturas, "construcao");
            Directory.CreateDirectory(pastaFotos);
            foreach (string velho in Directory.GetFiles(pastaFotos, "*.png")) File.Delete(velho);
            yield return null;
            Fotografar("1-antes-jangada", new Vector3(17f, 9f, -19f), new Vector3(0f, 2.5f, 0f));

            // ---------- Montagem ----------
            float inicio = Time.realtimeSinceStartup;
            CasaDeProva.Resultado casa = CasaDeProva.Montar(jangada);
            float montagem = (Time.realtimeSinceStartup - inicio) * 1000f;
            CombinadorConstrucao3D combinador = jangada.Combinador3D;
            inicio = Time.realtimeSinceStartup;
            combinador.RefazerAgora();
            float refazer = (Time.realtimeSinceStartup - inicio) * 1000f;
            Conferir(casa.recusadas == 0, $"casa de 12×12×3: {jangada.QuantidadeFundacoes} fundações e {casa.pecas} peças aceitas em {montagem:0} ms; " +
                     $"recusadas {casa.recusadas}{(casa.primeiraRecusa != null ? " (1ª: " + casa.primeiraRecusa + ")" : "")}");
            Conferir(combinador.Chamadas <= 120, $"desenho da casa: {combinador.Setores} setores, {combinador.Chamadas} chamadas (meta ≤ 120), " +
                     $"{combinador.Triangulos} triângulos; refazer tudo {refazer:0} ms ({refazer / Mathf.Max(1, combinador.Setores):0.0} ms por setor)");

            // ---------- Andar ----------
            float meia = MedidasJangada.Celula;
            Vector3 pe = Centro(CasaDeProva.EscadaTerreo.x - 1, 0, CasaDeProva.EscadaTerreo.z);
            yield return Colocar(pe, 90f); // olha para +X, para onde a escada sobe
            yield return Andar(Vector2.up, 1.8f);
            Vector3 topo = jogador.PosicaoLocalNaPlataforma;
            Conferir(jogador.NaJangada && Mathf.Abs(topo.y - MedidasJangada.AlturaAndar) < 0.05f && topo.x > (CasaDeProva.EscadaTerreo.x + 1) * meia,
                $"subiu a escada: parou em x {topo.x:0.00}, altura {topo.y:0.00} m (1º andar = {MedidasJangada.AlturaAndar:0.0})");
            yield return Andar(Vector2.down, 2.2f);
            Conferir(jogador.NaJangada && jogador.PosicaoLocalNaPlataforma.y < 0.1f, $"desceu a escada: altura {jogador.PosicaoLocalNaPlataforma.y:0.00} m");

            // Pular embaixo do piso: a cabeça não passa do teto.
            // Só vale se o pulo aconteceu: ele tem que subir e parar no teto (o pulo livre chega a ~1 m).
            float maiorPulo = 0f;
            yield return Colocar(Centro(-2, 0, 3), 0f);
            yield return Pular(altura => maiorPulo = altura);
            float limiteTeto = MedidasJangada.AlturaAndar - 0.2f - 1.75f;
            Conferir(jogador.NaJangada && maiorPulo > 0.2f && maiorPulo < limiteTeto + 0.05f,
                $"pulo embaixo do piso: pés até {maiorPulo:0.00} m (precisa subir, mas parar em {limiteTeto:0.00})");
            float puloLivre = 0f;
            Conferir(!LogicaConstrucao3D.TetoEm(jangada.Mapa, Centro(0, 4, 0), out _), "acima do telhado não há teto");
            jangada.RemoverPeca(jangada.Mapa.Superficie(0, 3, 4).id);
            yield return Colocar(Centro(0, 2, 4), 0f);
            yield return Pular(altura => puloLivre = altura);
            puloLivre -= 2f * MedidasJangada.AlturaAndar;
            Conferir(jogador.NaJangada && puloLivre > 0.8f, $"pulo sem teto em cima: {puloLivre:0.00} m (o teste acima não passa por falta de pulo)");

            // Parede de fora: empurrar por 2 s não atravessa nem cai na água.
            yield return Colocar(Centro(CasaDeProva.Fim, 1, 2), 90f);
            yield return Andar(Vector2.up, 2f);
            float x = jogador.PosicaoLocalNaPlataforma.x;
            Conferir(jogador.NaJangada && x < (CasaDeProva.Fim + 1) * meia - 0.2f, $"parede do 1º andar segura: x {x:0.00} m (parede em {(CasaDeProva.Fim + 1) * meia:0.0})");

            // Porta fechada segura; aberta, deixa passar.
            PecaConstruida porta = jangada.Dados.PecaNaBorda(0, 0, CasaDeProva.Inicio - 1, 0);
            bool portaOk = porta != null && porta.tipo == TiposPeca.Porta;
            if (portaOk)
            {
                Vector3 frente = Centro(0, 0, CasaDeProva.Inicio);
                yield return Colocar(frente, 180f);
                yield return Andar(Vector2.up, 1.2f);
                bool segurou = jogador.NaJangada && jogador.PosicaoLocalNaPlataforma.z > CasaDeProva.Inicio * meia + 0.1f;
                porta.aberta = true;
                yield return Colocar(frente, 180f);
                yield return Andar(Vector2.up, 1.6f);
                bool passou = !jogador.NaJangada || jogador.PosicaoLocalNaPlataforma.z < CasaDeProva.Inicio * meia;
                porta.aberta = false;
                Conferir(segurou && passou, $"porta: fechada {(segurou ? "segura" : "deixou passar")}, aberta {(passou ? "deixa passar" : "segurou")}");
            }
            else Conferir(false, "não achei a porta da frente");

            // Escada de mão do 1º ao 2º andar.
            Vector3Int mao = CasaDeProva.EscadaMaoPrimeiro;
            yield return Colocar(Centro(mao.x, mao.y, mao.z), 90f);
            yield return Andar(Vector2.up, 3.6f);
            Vector3 cima = jogador.PosicaoLocalNaPlataforma;
            Conferir(jogador.NaJangada && Mathf.Abs(cima.y - 2f * MedidasJangada.AlturaAndar) < 0.05f && cima.x > (mao.x + 1) * meia,
                $"subiu a escada de mão: parou em x {cima.x:0.00}, altura {cima.y:0.00} m (2º andar = {2f * MedidasJangada.AlturaAndar:0.0})");

            // ---------- Lixo com o fantasma na tela ----------
            var construtor = jogador.GetComponentInChildren<ConstrutorJogador>(true);
            if (construtor == null) construtor = FindAnyObjectByType<ConstrutorJogador>(FindObjectsInactive.Include);
            yield return Colocar(Centro(0, 0, 3), 0f);
            if (construtor != null)
            {
                var quadroConstrutor = (System.Action)System.Delegate.CreateDelegate(typeof(System.Action), construtor, "Update");
                foreach (string opcao in new[] { TiposPeca.Parede, TiposPeca.Escada, "fundacao", BausDaJangada.Pequeno, "deco_estante" })
                {
                    construtor.Ativar(true);
                    construtor.Escolher(opcao);
                    yield return new WaitForSeconds(0.7f); // cria o fantasma e os textos na primeira vez
                    // Só o que o construtor faz por quadro; o resto da cena é medido pelo medir-lixo.ps1.
                    int alocacoes = ContadorLixo.Alocacoes(() => { for (int i = 0; i < 60; i++) quadroConstrutor(); });
                    Conferir(alocacoes == 0, $"fantasma de {opcao}: {alocacoes} alocações de lixo em 60 quadros");
                }
                construtor.Escolher(TiposPeca.Parede);
                yield return null;
            }
            else Conferir(false, "não achei o ConstrutorJogador");

            if (construtor != null) yield return ProvarDecoracao(partida, construtor);

            yield return Colocar(Centro(-4, 0, 3), 35f);
            yield return null;
            Fotografar("2-depois-por-fora", new Vector3(17f, 9f, -19f), new Vector3(0f, 2.5f, 0f));
            Fotografar("3-por-dentro", Centro(-5, 0, 4) + Vector3.up * 1.6f, Centro(2, 0, -2) + Vector3.up * 1.2f);
            Fotografar("4-escada", Centro(-6, 0, -4) + Vector3.up * 1.7f, Centro(-3, 0, -3) + Vector3.up * 1.4f);
            Fotografar("5-telhado", new Vector3(13f, 13f, 13f), new Vector3(0f, 7f, 0f));
            if (construtor != null && Camera.main != null)
            {
                Transform olho = Camera.main.transform;
                FotografarMundo("6-fantasma", olho.position, olho.position + olho.forward);
                construtor.Ativar(false);
            }

            // ---------- Derrubar ----------
            Dictionary<string, int> antesDeDerrubar = ItensDaCasa(partida);
            int pecasAntes = jangada.Dados.pecas.Count;
            int decoracoesAntes = jangada.Dados.decoracoes.Count;
            PecaConstruida pilar = jangada.Mapa.Pilar(0, 0, 2, 2); // no meio da casa: sem parede perto para ajudar a segurar
            if (pilar != null)
            {
                int aviso = jangada.QuantasCaem(pilar.id);
                int cairam = jangada.RemoverPeca(pilar.id);
                Dictionary<string, int> depois = ItensDaCasa(partida);
                bool igual = Iguais(antesDeDerrubar, depois);
                int decoracoesCairam = decoracoesAntes - jangada.Dados.decoracoes.Count;
                Conferir(aviso >= 6 && cairam == aviso + 1 && jangada.Dados.pecas.Count == pecasAntes - cairam && igual,
                    $"tirar um pilar: avisou {aviso}, saíram {cairam}; material da casa + mochila {(igual ? "igual (100% de volta)" : "DIFERENTE")}");
                yield return null;
                Conferir(decoracoesNosPisosQueCaem > 0 && decoracoesCairam >= decoracoesNosPisosQueCaem && ObjetosDeDecoracao() == jangada.Dados.decoracoes.Count,
                    $"sem o piso, {decoracoesCairam} decorações caíram junto (mínimo {decoracoesNosPisosQueCaem}); sobraram {jangada.Dados.decoracoes.Count} nos dados e {ObjetosDeDecoracao()} na cena");
            }
            else Conferir(false, "não achei o pilar do meio");
            yield return new WaitForSeconds(1f);
            Fotografar("7-depois-de-derrubar", new Vector3(-17f, 8f, -17f), new Vector3(-4f, 2f, -4f));
            Fim(tudo ? "construção 3D" : "ver o relatório");
        }

        /// <summary>O caminho do jogador (mirar, girar, confirmar e remover) e depois a casa cheia de decorações.</summary>
        private IEnumerator ProvarDecoracao(Partida partida, ConstrutorJogador construtor)
        {
            const string estante = "deco_estante";
            yield return Colocar(Centro(-5, 0, 4), 90f);
            jogador.enabled = false; // a cabeça é mirada daqui
            Quaternion olhar = jogador.Cabeca.localRotation;
            jogador.Cabeca.localRotation = Quaternion.Euler(50f, 0f, 0f);
            foreach (Ingrediente i in BancoDecoracoes.De(estante).custo) partida.Inventario.Adicionar(i.id, i.quantidade);
            Dictionary<string, int> antes = ItensDaCasa(partida);
            int tabuas = partida.Inventario.QuantidadeComBaus("tabua");

            construtor.Ativar(true);
            construtor.Escolher(estante);
            for (int i = 0; i < 6; i++) construtor.Girar(); // 6 × 15°
            yield return null;
            yield return null;
            bool valido = construtor.AlvoValido;
            construtor.Confirmar();
            List<DecoracaoLivre> lista = jangada.Dados.decoracoes;
            bool certa = lista.Count == 1 && lista[0].tipo == estante && Mathf.Abs(lista[0].giro - 90f) < 0.01f && ObjetosDeDecoracao() == 1;
            Conferir(valido && certa && partida.Inventario.QuantidadeComBaus("tabua") < tabuas && Iguais(antes, ItensDaCasa(partida)),
                $"pôr uma estante girada 90° mirando no chão: {lista.Count} nos dados, {ObjetosDeDecoracao()} na cena, " +
                $"motivo {construtor.TextoMotivo ?? "nenhum"}");

            construtor.DefinirModo(ConstrutorJogador.ModoConstrutor.Remover);
            yield return null;
            yield return null;
            construtor.Confirmar();
            yield return null;
            Conferir(lista.Count == 0 && ObjetosDeDecoracao() == 0 && partida.Inventario.QuantidadeComBaus("tabua") == tabuas &&
                     Iguais(antes, ItensDaCasa(partida)), $"tirar a estante mirando nela: {lista.Count} nos dados, material igual ao de antes");
            construtor.DefinirModo(ConstrutorJogador.ModoConstrutor.Construir);
            construtor.Ativar(false);
            jogador.Cabeca.localRotation = olhar;
            jogador.enabled = true;

            // Uma decoração em cada piso que vai cair na prova do pilar: sem elas, a queda não provaria nada.
            PecaConstruida pilar = jangada.Mapa.Pilar(0, 0, 2, 2);
            var vaoCair = new List<int>();
            if (pilar != null) LogicaConstrucao3D.QuemCai(jangada.Mapa, pilar.id, vaoCair);
            int pisosQueCaem = 0;
            foreach (int id in vaoCair)
            {
                PecaConstruida piso = jangada.Dados.Peca(id);
                if (piso == null || piso.tipo != TiposPeca.Piso) continue;
                pisosQueCaem++;
                Vector3 centro = Centro(piso.x, piso.andar, piso.z);
                if (jangada.AdicionarDecoracao("deco_garrafas", centro.x, piso.andar, centro.z, 0f) != null) decoracoesNosPisosQueCaem++;
            }
            Conferir(pisosQueCaem > 0 && decoracoesNosPisosQueCaem == pisosQueCaem,
                $"{decoracoesNosPisosQueCaem} decorações nos {pisosQueCaem} pisos que o pilar segura");

            int postas = CasaDeProva.Decorar(jangada);
            int colisores = 0, triangulos = 0;
            foreach (Transform filho in jangada.transform)
            {
                if (filho.name != Jangada.NomeDecoracao) continue;
                colisores += filho.GetComponentsInChildren<Collider>(true).Length;
                foreach (MeshFilter malha in filho.GetComponentsInChildren<MeshFilter>(true))
                    for (int s = 0; s < malha.sharedMesh.subMeshCount; s++) triangulos += (int)malha.sharedMesh.GetIndexCount(s) / 3;
            }
            Conferir(postas == LogicaDecoracao.Maximo && ObjetosDeDecoracao() == postas && colisores == 0,
                $"casa decorada: {postas} decorações (máximo {LogicaDecoracao.Maximo}), {triangulos} triângulos, {colisores} colisores");
            yield return null;
            Fotografar("8-decoracao-por-dentro", Centro(-5, 0, 4) + Vector3.up * 1.6f, Centro(1, 0, 2) + Vector3.up * 0.5f);
        }

        private int decoracoesNosPisosQueCaem;

        /// <summary>Espere um quadro depois de tirar algo: o Destroy do Unity só vale no fim dele.</summary>
        private int ObjetosDeDecoracao()
        {
            int total = 0;
            foreach (Transform filho in jangada.transform)
                if (filho.name == Jangada.NomeDecoracao) total++;
            return total;
        }

        private static bool Iguais(Dictionary<string, int> a, Dictionary<string, int> b)
        {
            bool igual = a.Count == b.Count;
            foreach (KeyValuePair<string, int> par in a) igual &= b.TryGetValue(par.Key, out int q) && q == par.Value;
            return igual;
        }

        /// <summary>Custo de todas as peças em pé + tudo o que está com o jogador: derrubar não pode mudar este total.</summary>
        private Dictionary<string, int> ItensDaCasa(Partida partida)
        {
            var total = new Dictionary<string, int>();
            foreach (PecaConstruida peca in jangada.Dados.pecas)
                foreach (Ingrediente i in BancoPecas.De(peca.tipo).custo) Somar(total, i.id, i.quantidade);
            foreach (DecoracaoLivre decoracao in jangada.Dados.decoracoes)
                foreach (Ingrediente i in BancoDecoracoes.De(decoracao.tipo).custo) Somar(total, i.id, i.quantidade);
            foreach (PilhaItem pilha in partida.Inventario.ParaSalvar()) Somar(total, pilha.id, pilha.quantidade);
            return total;
        }

        private static void Somar(Dictionary<string, int> total, string id, int quantidade)
        {
            total.TryGetValue(id, out int antes);
            total[id] = antes + quantidade;
        }

        private static Vector3 Centro(int x, int andar, int z) =>
            new Vector3((x + 0.5f) * MedidasJangada.Celula, andar * MedidasJangada.AlturaAndar, (z + 0.5f) * MedidasJangada.Celula);

        private IEnumerator Colocar(Vector3 local, float rumoLocal)
        {
            mover = Vector2.zero;
            jogador.Teleportar(jangada.transform.TransformPoint(local + Vector3.up * 0.1f), jangada.transform.eulerAngles.y + rumoLocal);
            for (int i = 0; i < 5; i++) yield return null;
        }

        private IEnumerator Pular(System.Action<float> resultado)
        {
            float maior = jogador.PosicaoLocalNaPlataforma.y;
            pular = true;
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                yield return null;
                if (t > 0.1f) pular = false; // um toque só
                maior = Mathf.Max(maior, jogador.PosicaoLocalNaPlataforma.y);
            }
            pular = false;
            resultado(maior);
        }

        private IEnumerator Andar(Vector2 direcao, float segundos)
        {
            mover = direcao;
            for (float t = 0f; t < segundos; t += Time.deltaTime) yield return null;
            mover = Vector2.zero;
            yield return null;
        }

        private void Fotografar(string nome, Vector3 local, Vector3 alvoLocal) =>
            FotografarMundo(nome, jangada.transform.TransformPoint(local), jangada.transform.TransformPoint(alvoLocal));

        private void FotografarMundo(string nome, Vector3 posicao, Vector3 alvo)
        {
            if (Camera.main == null) return;
            if (cameraFoto == null)
            {
                cameraFoto = new GameObject("Câmera da prova").AddComponent<Camera>();
                cameraFoto.enabled = false;
                texturaFoto = new RenderTexture(1920, 1080, 24);
            }
            cameraFoto.CopyFrom(Camera.main);
            cameraFoto.transform.position = posicao;
            cameraFoto.transform.LookAt(alvo);
            cameraFoto.targetTexture = texturaFoto;
            cameraFoto.Render();
            RenderTexture antes = RenderTexture.active;
            RenderTexture.active = texturaFoto;
            var imagem = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            imagem.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            RenderTexture.active = antes;
            File.WriteAllBytes(Path.Combine(pastaFotos, nome + ".png"), imagem.EncodeToPNG());
            Destroy(imagem);
        }

        private void Fim(string mensagem)
        {
            mover = Vector2.zero;
            relatorio.AppendLine((tudo ? "TUDO CERTO: " : "FALHOU: ") + mensagem);
            Directory.CreateDirectory(PastaLogs);
            File.WriteAllText(Path.Combine(PastaLogs, "prova-construcao.txt"), relatorio.ToString(), Encoding.UTF8);
            Debug.Log("[ProvaConstrucao] " + relatorio);
            Terminar(tudo && mensagem == "construção 3D", mensagem);
        }
    }
}
