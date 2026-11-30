using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Como foi o carregamento de um espaço de save.</summary>
    public enum SituacaoSave
    {
        /// <summary>Não havia save: jogo novo.</summary>
        Novo,
        /// <summary>Carregou o save normal.</summary>
        Ok,
        /// <summary>O jogo fechou no meio da troca de arquivos: usou o arquivo novo (.tmp), que estava completo.</summary>
        RecuperadoDoTemporario,
        /// <summary>O save estava estragado: voltou para a cópia anterior (.bak).</summary>
        RecuperadoDaCopia,
        /// <summary>Save e cópia estragados: começou um jogo novo; o arquivo estragado foi guardado à parte.</summary>
        Corrompido,
    }

    /// <summary>Resultado de <see cref="ArmazemSave.Carregar"/>.</summary>
    public struct ResultadoCarregar
    {
        public EstadoJogo estado;   // null quando é jogo novo
        public SituacaoSave situacao;
        /// <summary>false se nem guardar o arquivo estragado deu certo: aí não pode salvar por cima.</summary>
        public bool podeSalvar;
    }

    /// <summary>
    /// Save versão 2 (seção 7.8 do plano), em lógica pura para dar para testar:
    /// - 3 espaços de save (save1.json, save2.json, save3.json);
    /// - grava num arquivo temporário, confere se ele abre, guarda o save anterior como .bak e só então troca;
    /// - se o save estragar, carrega o .bak e avisa; nada estragado é apagado (vira .problema-DATA);
    /// - o save.json antigo (versão 1, de antes dos espaços) vira o espaço 1, com migração.
    /// </summary>
    public class ArmazemSave
    {
        public const int VersaoAtual = 4;
        public const int QuantidadeEspacos = 3;

        private readonly string pasta;

        public ArmazemSave(string pasta)
        {
            this.pasta = pasta;
        }

        public string Caminho(int espaco) => Path.Combine(pasta, $"save{espaco}.json");
        private string Temporario(int espaco) => Caminho(espaco) + ".tmp";
        private string Copia(int espaco) => Caminho(espaco) + ".bak";
        private string Legado => Path.Combine(pasta, "save.json");
        /// <summary>Cópia intocada do save antes de ele passar para o formato novo (ex.: save1.json.v3).</summary>
        public string CopiaDaVersao(int espaco, int versao) => Caminho(espaco) + ".v" + versao;

        /// <summary>Existe algum save (ou cópia) neste espaço?</summary>
        public bool Existe(int espaco) =>
            File.Exists(Caminho(espaco)) || File.Exists(Temporario(espaco)) || File.Exists(Copia(espaco));

        public ResultadoCarregar Carregar(int espaco)
        {
            ValidarEspaco(espaco);
            var resultado = new ResultadoCarregar { podeSalvar = true, situacao = SituacaoSave.Novo };
            if (!MigrarLegado(espaco))
            {
                // Há um save antigo que não deu para trazer: não salvar nada no espaço 1, senão ele
                // passaria a existir e o antigo nunca mais seria importado.
                resultado.podeSalvar = false;
                return resultado;
            }

            string principal = Caminho(espaco);
            string temporario = Temporario(espaco);
            string copia = Copia(espaco);

            EstadoJogo estado = Ler(principal, out int versaoLida);
            if (estado != null)
            {
                GuardarVersaoAntiga(espaco, principal, versaoLida);
                resultado.estado = estado;
                resultado.situacao = SituacaoSave.Ok;
                return resultado;
            }

            // Fechou no meio da troca: o .tmp é o save mais novo e já foi conferido ao ser escrito.
            estado = Ler(temporario, out versaoLida);
            if (estado != null)
            {
                GuardarVersaoAntiga(espaco, temporario, versaoLida);
                resultado.podeSalvar = GuardarEstragado(principal) && Trocar(temporario, principal);
                resultado.estado = estado;
                resultado.situacao = SituacaoSave.RecuperadoDoTemporario;
                return resultado;
            }

            estado = Ler(copia, out versaoLida);
            if (estado != null)
            {
                GuardarVersaoAntiga(espaco, copia, versaoLida);
                // O estragado (e um .tmp estragado, se houver) sai do caminho e a cópia vira o save,
                // para o próximo save não jogar a cópia boa fora.
                resultado.podeSalvar = GuardarEstragado(principal) && GuardarEstragado(temporario) && Copiar(copia, principal);
                resultado.estado = estado;
                resultado.situacao = SituacaoSave.RecuperadoDaCopia;
                return resultado;
            }

            // Nada abriu. Se existia algum arquivo (inclusive só um .bak), é save estragado: guarda tudo
            // à parte (nada é apagado) e avisa, em vez de tratar como jogo novo.
            if (File.Exists(principal) || File.Exists(temporario) || File.Exists(copia))
            {
                bool guardouPrincipal = GuardarEstragado(principal);
                bool guardouTemporario = GuardarEstragado(temporario);
                bool guardouCopia = GuardarEstragado(copia);
                resultado.podeSalvar = guardouPrincipal && guardouTemporario && guardouCopia;
                resultado.situacao = SituacaoSave.Corrompido;
            }
            return resultado;
        }

        /// <summary>Grava o estado no espaço com segurança. Devolve null se deu certo, ou a mensagem do erro.</summary>
        public string Salvar(int espaco, EstadoJogo estado)
        {
            ValidarEspaco(espaco);
            if (!Valido(estado)) return "estado sem jangada: não salvo para não estragar o save";
            try
            {
                Directory.CreateDirectory(pasta);
                string principal = Caminho(espaco);
                string temporario = Temporario(espaco);
                string copia = Copia(espaco);

                estado.versao = VersaoAtual;
                File.WriteAllText(temporario, JsonUtility.ToJson(estado));
                if (Ler(temporario, out _) == null) return "o arquivo novo não abriu depois de escrito";

                // O save atual vira a cópia (.bak) e o novo toma o lugar dele.
                if (File.Exists(principal))
                {
                    if (File.Exists(copia)) File.Delete(copia);
                    File.Move(principal, copia);
                }
                File.Move(temporario, principal);
                return null;
            }
            catch (Exception erro)
            {
                return erro.Message;
            }
        }

        /// <summary>Apaga o espaço inteiro (save, temporário e cópia). Usado por "Novo jogo".</summary>
        public string Apagar(int espaco)
        {
            ValidarEspaco(espaco);
            try
            {
                foreach (string arquivo in new[] { Caminho(espaco), Temporario(espaco), Copia(espaco) })
                {
                    if (File.Exists(arquivo)) File.Delete(arquivo);
                }
                for (int versao = 1; versao < VersaoAtual; versao++)
                    if (File.Exists(CopiaDaVersao(espaco, versao))) File.Delete(CopiaDaVersao(espaco, versao));
                if (espaco == 1)
                {
                    if (File.Exists(Legado)) File.Delete(Legado);
                    if (File.Exists(Legado + ".tmp")) File.Delete(Legado + ".tmp");
                }
                return null;
            }
            catch (Exception erro)
            {
                return erro.Message;
            }
        }

        /// <summary>Lê e confere um arquivo de save; null se não existir ou estiver estragado.</summary>
        private static EstadoJogo Ler(string caminho, out int versaoLida)
        {
            versaoLida = 0;
            try
            {
                if (!File.Exists(caminho)) return null;
                string texto = File.ReadAllText(caminho);
                EstadoJogo estado = JsonUtility.FromJson<EstadoJogo>(texto);
                if (!Valido(estado) || estado.versao > VersaoAtual) return null;
                versaoLida = estado.versao;
                Migrar(estado);
                return estado;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Guarda uma vez só o arquivo da versão antiga, antes de o jogo gravar no formato novo. O .bak não basta:
        /// o segundo save já o troca por um do formato novo. Se a cópia falhar, o jogo abre do mesmo jeito.
        /// </summary>
        private void GuardarVersaoAntiga(int espaco, string origem, int versaoLida)
        {
            if (versaoLida <= 0 || versaoLida >= VersaoAtual) return;
            string destino = CopiaDaVersao(espaco, versaoLida);
            if (!File.Exists(destino) && !Copiar(origem, destino))
                Debug.LogWarning("Não consegui guardar a cópia do save da versão " + versaoLida);
        }

        private static bool Valido(EstadoJogo estado) =>
            estado != null && estado.jangada != null && estado.jangada.celulas != null && estado.jangada.celulas.Count > 0;

        /// <summary>
        /// Atualiza saves de versões antigas. Depois do lançamento, toda mudança no EstadoJogo
        /// precisa de um passo aqui (seção 7.8).
        /// </summary>
        private static void Migrar(EstadoJogo estado)
        {
            // 1 → 2: só mudou onde o arquivo fica (espaços); os campos são os mesmos.
            if (estado.versao < 2) estado.versao = 2;

            // 2 → 3 (E1a): blocos da expansão com valores padrão; tempos viraram double (o JSON lê igual).
            if (estado.versao < 3)
            {
                if (string.IsNullOrEmpty(estado.plataformaJogador))
                    estado.plataformaJogador = estado.jogadorNaJangada ? "jangada" : "mundo";
                estado.versao = 3;
            }

            // 3 → 4 (fase 1 do Plano-evolucao.md): as paredes viram peças da construção 3D. A mochila antiga é
            // distribuída nos espaços por Inventario.Vincular, que conhece o limite de cada item. Campanha (ato 0) e
            // tubarões (lista vazia) são deduzidos pelos próprios sistemas, nas tarefas V2-01 e V2-03.
            if (estado.versao < 4) estado.versao = 4;
            // Sempre: nada de bloco ou lista nula (saves feitos à mão ou por versões de teste).
            // As fundações continuam obrigatórias (Valido); listas opcionais antigas também podem faltar.
            if (estado.inventario == null) estado.inventario = new List<PilhaItem>();
            if (estado.coletadosNaIlha == null) estado.coletadosNaIlha = new List<string>();
            if (estado.jangada.estacoes == null) estado.jangada.estacoes = new List<DadosEstacao>();
            if (estado.jangada.paredes == null) estado.jangada.paredes = new List<DadosParede>();
            for (int i = 0; i < estado.jangada.estacoes.Count; i++)
            {
                DadosEstacao estacao = estado.jangada.estacoes[i];
                if (estacao == null) continue;
                if (estacao.guardado == null) estacao.guardado = new List<PilhaItem>();
                if (estacao.bau == null) estacao.bau = new List<EspacoItem>();
            }
            PrepararConstrucao(estado.jangada);
            if (estado.mochila == null) estado.mochila = new List<EspacoItem>();
            if (estado.bolsaChave == null) estado.bolsaChave = new List<PilhaItem>();
            if (estado.sobras == null) estado.sobras = new List<PilhaItem>();
            if (estado.outrosJogadores == null) estado.outrosJogadores = new List<DadosJogador>();
            if (estado.campanha == null) estado.campanha = new DadosCampanha();
            if (estado.campanha.marcos == null) estado.campanha.marcos = new List<MarcoCampanha>();
            if (estado.tubaroes == null) estado.tubaroes = new List<DadosTubarao>();
            if (string.IsNullOrEmpty(estado.dificuldade)) estado.dificuldade = "normal";
            if (estado.progressao == null) estado.progressao = new DadosProgressao();
            if (estado.progressao.nivel < 1) estado.progressao.nivel = 1;
            if (estado.progressao.desbloqueios == null) estado.progressao.desbloqueios = new List<string>();
            if (estado.progressao.receitasPremiadas == null) estado.progressao.receitasPremiadas = new List<string>();
            if (estado.progressao.xpNaJanela == null) estado.progressao.xpNaJanela = new List<ContadorXP>();
            if (estado.receitasConhecidas == null) estado.receitasConhecidas = new List<string>();
            if (estado.ilhas == null) estado.ilhas = new List<DadosIlhaTematica>();
            if (estado.encontros == null) estado.encontros = new DadosEncontros();
            if (estado.encontros.navio == null) estado.encontros.navio = new DadosNavio();
            if (estado.encontros.drop == null) estado.encontros.drop = new DadosDrop();
            if (estado.equipamento == null) estado.equipamento = new DadosEquipamento();
            if (estado.final == null) estado.final = new DadosFinal();
            if (estado.encontros.drop.lootRestante == null) estado.encontros.drop.lootRestante = new List<PilhaItem>();
            if (estado.encontros.navio.vidaPontosFracos == null) estado.encontros.navio.vidaPontosFracos = new List<float>();
            if (estado.encontros.navio.bausSaqueados == null) estado.encontros.navio.bausSaqueados = new List<string>();
            if (estado.encontros.navio.atiradoresVivos == null) estado.encontros.navio.atiradoresVivos = new List<bool>();
            for (int i = estado.ilhas.Count - 1; i >= 0; i--)
            {
                DadosIlhaTematica ilha = estado.ilhas[i];
                if (ilha == null) { estado.ilhas.RemoveAt(i); continue; }
                if (ilha.coletados == null) ilha.coletados = new List<string>();
                if (ilha.puzzlesResolvidos == null) ilha.puzzlesResolvidos = new List<string>();
                if (ilha.gatilhos == null) ilha.gatilhos = new List<ValorGatilho>();
                if (ilha.colecionaveis == null) ilha.colecionaveis = new List<string>();
            }
            if (string.IsNullOrEmpty(estado.plataformaJogador))
                estado.plataformaJogador = estado.jogadorNaJangada ? "jangada" : "mundo";
        }

        /// <summary>
        /// Construção 3D sempre utilizável: passa as paredes antigas para peças (sem repetir a mesma borda) e garante
        /// um id único em cada peça e decoração.
        /// </summary>
        public static void PrepararConstrucao(DadosJangada jangada)
        {
            if (jangada.pecas == null) jangada.pecas = new List<PecaConstruida>();
            if (jangada.decoracoes == null) jangada.decoracoes = new List<DecoracaoLivre>();
            if (jangada.paredes == null) jangada.paredes = new List<DadosParede>();
            jangada.pecas.RemoveAll(p => p == null || string.IsNullOrEmpty(p.tipo));
            jangada.decoracoes.RemoveAll(d => d == null || string.IsNullOrEmpty(d.tipo));

            foreach (DadosParede antiga in jangada.paredes)
            {
                if (antiga == null) continue;
                bool repetida = jangada.pecas.Exists(p => p.tipo == TiposPeca.MeiaParede && p.andar == 0 &&
                                                          p.x == antiga.x && p.z == antiga.z && p.lado == antiga.lado);
                if (!repetida) jangada.pecas.Add(new PecaConstruida(TiposPeca.MeiaParede, antiga.x, 0, antiga.z, antiga.lado));
            }
            jangada.paredes.Clear();

            var usados = new HashSet<int>();
            int maior = 0;
            foreach (PecaConstruida peca in jangada.pecas)
            {
                if (!usados.Add(peca.id)) peca.id = 0; // repetido: ganha um número novo abaixo
                maior = Math.Max(maior, peca.id);
            }
            foreach (DecoracaoLivre decoracao in jangada.decoracoes)
            {
                if (!usados.Add(decoracao.id)) decoracao.id = 0;
                maior = Math.Max(maior, decoracao.id);
            }
            jangada.proximoId = Math.Max(Math.Max(1, jangada.proximoId), maior + 1);
            foreach (PecaConstruida peca in jangada.pecas) if (peca.id <= 0) peca.id = jangada.NovoId();
            foreach (DecoracaoLivre decoracao in jangada.decoracoes) if (decoracao.id <= 0) decoracao.id = jangada.NovoId();
        }

        /// <summary>
        /// O save.json de antes dos espaços vira o espaço 1 (se o espaço 1 ainda não existir). Se o jogo
        /// antigo fechou no meio da troca, a única cópia é o save.json.tmp: ele vale também.
        /// Devolve false se havia save antigo e não deu para trazê-lo.
        /// </summary>
        private bool MigrarLegado(int espaco)
        {
            if (espaco != 1 || Existe(1)) return true;
            string origem = File.Exists(Legado) ? Legado : (File.Exists(Legado + ".tmp") ? Legado + ".tmp" : null);
            if (origem == null) return true;
            try
            {
                File.Move(origem, Caminho(1));
                return true;
            }
            catch (Exception erroMover)
            {
                // Mover pode falhar com o arquivo preso; copiar ainda traz o progresso.
                try
                {
                    File.Copy(origem, Caminho(1));
                    return true;
                }
                catch (Exception)
                {
                    Debug.LogWarning("Não consegui trazer o save antigo: " + erroMover.Message);
                    return false;
                }
            }
        }

        /// <summary>Tira um arquivo estragado do caminho sem apagar (vira .problema-DATA).</summary>
        private static bool GuardarEstragado(string caminho)
        {
            if (!File.Exists(caminho)) return true;
            try
            {
                string destino = caminho + ".problema-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                File.Move(caminho, destino);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool Trocar(string origem, string destino)
        {
            try
            {
                if (File.Exists(destino)) File.Delete(destino);
                File.Move(origem, destino);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool Copiar(string origem, string destino)
        {
            try
            {
                File.Copy(origem, destino, true);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void ValidarEspaco(int espaco)
        {
            if (espaco < 1 || espaco > QuantidadeEspacos) throw new ArgumentOutOfRangeException(nameof(espaco), "Os espaços de save vão de 1 a 3.");
        }
    }
}
