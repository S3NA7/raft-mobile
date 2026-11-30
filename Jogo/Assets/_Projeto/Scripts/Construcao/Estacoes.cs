using System.Runtime.CompilerServices;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Itens;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// O que cada estação faz: o texto do botão Usar, a ação ao usar e o que acontece
    /// com o passar do tempo. Tudo trabalha só com os dados (<see cref="DadosEstacao"/>).
    /// </summary>
    public static class Estacoes
    {
        // A grelha assa o primeiro destes que o jogador tiver (o mais nutritivo primeiro).
        private static readonly string[] Crus = { "carne_tubarao", "peixe_cru", "batata" };

        private static string Assado(string cru)
        {
            switch (cru)
            {
                case "carne_tubarao": return "carne_tubarao_assada";
                case "peixe_cru": return "peixe_assado";
                default: return "batata_assada";
            }
        }

        private static string PrimeiroCru(Inventario inventario)
        {
            foreach (string cru in Crus)
            {
                if (inventario.Tem(cru)) return cru;
            }
            return null;
        }

        // ---------- Tempo ----------

        public static void Atualizar(Jangada jangada, DadosEstacao estacao, float dt)
        {
            if (estacao.Ocupada && estacao.tempoRestante > 0f)
            {
                estacao.tempoRestante = Mathf.Max(0f, estacao.tempoRestante - dt);
            }
            if (estacao.tipo == "rede") ColetarComRede(jangada, estacao);
        }

        private static void ColetarComRede(Jangada jangada, DadosEstacao rede)
        {
            Balanceamento b = Balanceamento.Atual;
            if (rede.TotalGuardado >= b.capacidadeRede) return;

            Vector3 ponto = jangada.PontoDaRede(rede);
            float raio2 = b.raioRede * b.raioRede;
            for (int i = ItemFlutuante.Todos.Count - 1; i >= 0; i--)
            {
                ItemFlutuante item = ItemFlutuante.Todos[i];
                if (item.Preso || !item.Boiando || item.Definicao == null) continue;
                Vector3 diferenca = item.transform.position - ponto;
                diferenca.y = 0f;
                if (diferenca.sqrMagnitude > raio2) continue;

                item.Preso = true; // ninguém mais pega neste quadro
                Respingos.Em(item.transform.position, 0.3f); // P7-03: respingo leve ao capturar da água
                Guardar(rede, item.Definicao.id, item.Quantidade);
                item.Devolver(); // volta para o pool
                if (rede.TotalGuardado >= b.capacidadeRede) return;
            }
        }

        private static void Guardar(DadosEstacao estacao, string id, int quantidade)
        {
            for (int i = 0; i < estacao.guardado.Count; i++)
            {
                if (estacao.guardado[i].id != id) continue;
                PilhaItem pilha = estacao.guardado[i];
                pilha.quantidade += quantidade;
                estacao.guardado[i] = pilha;
                return;
            }
            estacao.guardado.Add(new PilhaItem(id, quantidade));
        }

        // ---------- Botão Usar ----------

        // O cache acompanha os dados sem mantê-los vivos depois de sair da partida.
        private sealed class RotuloGuardado
        {
            public RotuloGuardado() { }
            public string tipo, produzindo, cru, texto;
            public int segundos, total, versao = -1;
            public bool ativa, noite, pronta, ocupada;
        }

        private static readonly ConditionalWeakTable<DadosEstacao, RotuloGuardado> rotulos =
            new ConditionalWeakTable<DadosEstacao, RotuloGuardado>();

        public static string Rotulo(DadosEstacao estacao, ICapacidadesInteracao capacidades)
        {
            if (estacao.tipo == "ancora") return Textos.T(capacidades.Ancorada ? "estacao.recolher_ancora" : "estacao.baixar_ancora");
            var inventario = capacidades.Inventario;
            RotuloGuardado guardado = rotulos.GetOrCreateValue(estacao);
            int segundos = estacao.Ocupada ? Mathf.CeilToInt(estacao.tempoRestante) : 0;
            int total = estacao.tipo == "rede" ? estacao.TotalGuardado : 0;
            string cru = estacao.tipo == "grelha" && !estacao.Ocupada ? PrimeiroCru(inventario) : null;
            bool noite = estacao.tipo == "cama" && CicloDia.EhNoite(capacidades.HoraDoDia);
            if (guardado.versao == Textos.Versao && guardado.tipo == estacao.tipo &&
                guardado.produzindo == estacao.produzindo && guardado.segundos == segundos &&
                guardado.total == total && guardado.cru == cru && guardado.ativa == estacao.ativa &&
                guardado.noite == noite && guardado.pronta == estacao.Pronta && guardado.ocupada == estacao.Ocupada)
                return guardado.texto;

            guardado.versao = Textos.Versao;
            guardado.tipo = estacao.tipo;
            guardado.produzindo = estacao.produzindo;
            guardado.segundos = segundos;
            guardado.total = total;
            guardado.cru = cru;
            guardado.ativa = estacao.ativa;
            guardado.noite = noite;
            guardado.pronta = estacao.Pronta;
            guardado.ocupada = estacao.Ocupada;
            return guardado.texto = MontarRotulo(estacao, capacidades);
        }

        private static string MontarRotulo(DadosEstacao estacao, ICapacidadesInteracao capacidades)
        {
            var inventario = capacidades.Inventario;
            switch (estacao.tipo)
            {
                case "purificador":
                    if (estacao.Pronta) return Textos.T("estacao.pegar_agua");
                    if (estacao.Ocupada) return Textos.F("estacao.purificando", Mathf.CeilToInt(estacao.tempoRestante));
                    return Textos.T("estacao.purificar_curto");

                case "grelha":
                    if (estacao.Pronta) return Textos.F("interacao.pegar", BancoItens.Nome(estacao.produzindo));
                    if (estacao.Ocupada) return Textos.F("estacao.assando", Mathf.CeilToInt(estacao.tempoRestante));
                    string cru = PrimeiroCru(inventario);
                    return cru != null ? Textos.F("estacao.assar_curto", BancoItens.Nome(cru)) : Textos.T("estacao.usar_grelha");

                case "horta":
                    if (estacao.Pronta) return Textos.T("estacao.colher");
                    if (estacao.Ocupada) return Textos.F("estacao.crescendo", Mathf.CeilToInt(estacao.tempoRestante));
                    return Textos.T("estacao.plantar");

                case "rede":
                    int total = estacao.TotalGuardado;
                    return total > 0 ? Textos.F("estacao.esvaziar_rede", total) : null;

                case "vela":
                    return estacao.ativa ? Textos.T("estacao.baixar_vela") : Textos.T("estacao.icar_vela");

                case "farol": // E12: o DiretorFinal lê estacao.ativa
                    return estacao.ativa ? Textos.T("estacao.desligar_farol") : Textos.T("estacao.ligar_farol");

                case BausDaJangada.Pequeno:
                case BausDaJangada.Grande:
                    return Textos.T("estacao.abrir_bau");

                case "cama":
                    return CicloDia.EhNoite(capacidades.HoraDoDia) ? Textos.T("estacao.dormir") : Textos.T("estacao.cama");
            }
            return null;
        }

        public static ResultadoInteracao Interagir(Jangada jangada, DadosEstacao estacao, in ContextoInteracao contexto)
        {
            var partida = contexto.capacidades;
            if (estacao.tipo == "ancora")
            {
                partida.Ancorar(!partida.Ancorada);
                return ResultadoInteracao.Concluida;
            }
            Inventario inventario = partida.Inventario;
            Balanceamento b = Balanceamento.Atual;

            switch (estacao.tipo)
            {
                case "purificador":
                case "grelha":
                case "horta":
                    if (estacao.Pronta)
                    {
                        int quantidade = estacao.tipo == "horta" ? b.colheitaHorta : 1;
                        partida.Dar(estacao.produzindo, quantidade);
                        if (estacao.tipo == "horta" && jangada != null)
                        {
                            // P7-03: folhas ao colher da horta.
                            Vector3 posHorta = jangada.transform.TransformPoint(jangada.PosicaoLocal(new Vector2Int(estacao.x, estacao.z), estacao.andar)) + Vector3.up * 0.45f;
                            EfeitosColeta.Folhas(posHorta, 7);
                        }
                        estacao.produzindo = "";
                        return ResultadoInteracao.Concluida;
                    }
                    if (estacao.Ocupada) return ResultadoInteracao.Indisponivel;
                    return Iniciar(estacao, partida, inventario, b);

                case "rede":
                    return EsvaziarRede(estacao, partida);

                case BausDaJangada.Pequeno:
                case BausDaJangada.Grande:
                    partida.AbrirBau(estacao);
                    return ResultadoInteracao.Concluida;

                case "farol":
                    estacao.ativa = !estacao.ativa;
                    if (estacao.ativa && !LogicaFinal.EhNoite(partida.HoraDoDia))
                        partida.Avisar(Textos.T("aviso.farol_so_noite"));
                    return ResultadoInteracao.Concluida;

                case "vela":
                    estacao.ativa = !estacao.ativa;
                    // Ao içar, a vela vira para onde o jogador está olhando.
                    if (estacao.ativa) estacao.angulo = contexto.rumo;
                    return ResultadoInteracao.Concluida;

                case "cama":
                    partida.DefinirCama(new Vector2Int(estacao.x, estacao.z), estacao.andar);
                    partida.Dormir();
                    return ResultadoInteracao.Concluida;
            }
            return ResultadoInteracao.Indisponivel;
        }

        /// <summary>Passa o que couber na mochila; o resto continua na rede.</summary>
        private static ResultadoInteracao EsvaziarRede(DadosEstacao rede, ICapacidadesInteracao partida)
        {
            bool faltouEspaco = false;
            for (int i = rede.guardado.Count - 1; i >= 0; i--)
            {
                PilhaItem pilha = rede.guardado[i];
                while (pilha.quantidade > 0 && partida.PodeColetar(pilha.id, 1))
                {
                    // O barril abre em vários itens: um de cada vez, conferindo o espaço. O resto vai de uma vez só.
                    int parte = pilha.id == "barril" ? 1 : Mathf.Min(pilha.quantidade, partida.Inventario.CabeQuantos(pilha.id));
                    if (parte <= 0) break;
                    partida.Coletar(BancoItens.Item(pilha.id), parte);
                    pilha.quantidade -= parte;
                }
                if (pilha.quantidade > 0) { rede.guardado[i] = pilha; faltouEspaco = true; }
                else rede.guardado.RemoveAt(i);
            }
            if (!faltouEspaco) return ResultadoInteracao.Concluida;
            partida.Avisar(Textos.T("hud.mochila_cheia"));
            return ResultadoInteracao.FaltamRecursos;
        }

        private static ResultadoInteracao Iniciar(DadosEstacao estacao, ICapacidadesInteracao partida, Inventario inventario, Balanceamento b)
        {
            switch (estacao.tipo)
            {
                case "purificador":
                    if (!inventario.Tem("copo") || !inventario.Tem("tabua"))
                    {
                        partida.Avisar(Textos.T("aviso.purificador_materiais"));
                        return ResultadoInteracao.FaltamRecursos;
                    }
                    inventario.Remover("copo");
                    inventario.Remover("tabua");
                    estacao.produzindo = "copo_agua";
                    estacao.tempoRestante = b.tempoPurificar;
                    return ResultadoInteracao.Concluida;

                case "grelha":
                    string cru = PrimeiroCru(inventario);
                    if (cru == null || !inventario.Tem("tabua"))
                    {
                        partida.Avisar(cru == null ? Textos.T("aviso.sem_comida_crua") : Textos.T("aviso.precisa_tabua"));
                        return ResultadoInteracao.FaltamRecursos;
                    }
                    inventario.Remover(cru);
                    inventario.Remover("tabua");
                    estacao.produzindo = Assado(cru);
                    estacao.tempoRestante = b.tempoAssar;
                    return ResultadoInteracao.Concluida;

                case "horta":
                    if (!inventario.Remover("batata"))
                    {
                        partida.Avisar(Textos.T("aviso.precisa_batata"));
                        return ResultadoInteracao.FaltamRecursos;
                    }
                    estacao.produzindo = "batata";
                    estacao.tempoRestante = b.tempoHorta;
                    return ResultadoInteracao.Concluida;
            }
            return ResultadoInteracao.Indisponivel;
        }
    }
}
