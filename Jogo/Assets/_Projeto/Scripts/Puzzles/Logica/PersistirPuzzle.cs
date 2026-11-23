using System;
using System.Collections.Generic;
using Jogo.Core;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Helpers puros (Jogo.Core) para ler e gravar o progresso de puzzles, gatilhos
    /// e colecionáveis dentro de <see cref="EstadoJogo.ilhas"/> (save v3, GDD seção 22).
    /// </summary>
    public static class PersistirPuzzle
    {
        /// <summary>Sufixo de <see cref="ValorGatilho.id"/> usado para salvar o passo de puzzles em Sequência.</summary>
        public const string SufixoProgressoSequencia = "/__sequencia";

        public static string ChaveProgressoSequencia(string idPuzzle)
        {
            return string.IsNullOrEmpty(idPuzzle) ? "" : idPuzzle + SufixoProgressoSequencia;
        }

        /// <summary>Procura a ilha pelo id estável sem criar registro novo.</summary>
        public static DadosIlhaTematica ObterIlha(EstadoJogo estado, string idIlha)
        {
            if (estado?.ilhas == null || string.IsNullOrEmpty(idIlha)) return null;
            for (int i = 0; i < estado.ilhas.Count; i++)
            {
                DadosIlhaTematica ilha = estado.ilhas[i];
                if (ilha != null && string.Equals(ilha.id, idIlha, StringComparison.Ordinal))
                    return ilha;
            }
            return null;
        }

        /// <summary>Procura ou cria o bloco <see cref="DadosIlhaTematica"/> no save.</summary>
        public static DadosIlhaTematica ObterOuCriarIlha(EstadoJogo estado, string idIlha)
        {
            if (estado == null || string.IsNullOrEmpty(idIlha)) return null;
            if (estado.ilhas == null) estado.ilhas = new List<DadosIlhaTematica>();

            DadosIlhaTematica existente = ObterIlha(estado, idIlha);
            if (existente != null)
            {
                GarantirListas(existente);
                return existente;
            }

            var nova = new DadosIlhaTematica
            {
                id = idIlha,
                bioma = idIlha,
            };
            estado.ilhas.Add(nova);
            return nova;
        }

        public static bool PuzzleResolvido(DadosIlhaTematica ilha, string idPuzzle)
        {
            if (ilha?.puzzlesResolvidos == null || string.IsNullOrEmpty(idPuzzle)) return false;
            return Contem(ilha.puzzlesResolvidos, idPuzzle);
        }

        public static bool MarcarPuzzleResolvido(DadosIlhaTematica ilha, string idPuzzle)
        {
            if (ilha == null || string.IsNullOrEmpty(idPuzzle)) return false;
            GarantirListas(ilha);
            if (Contem(ilha.puzzlesResolvidos, idPuzzle)) return false;
            ilha.puzzlesResolvidos.Add(idPuzzle);
            return true;
        }

        public static bool TentarObterValorGatilho(DadosIlhaTematica ilha, string idGatilho, out int valor)
        {
            valor = 0;
            if (ilha?.gatilhos == null || string.IsNullOrEmpty(idGatilho)) return false;
            for (int i = 0; i < ilha.gatilhos.Count; i++)
            {
                if (string.Equals(ilha.gatilhos[i].id, idGatilho, StringComparison.Ordinal))
                {
                    valor = ilha.gatilhos[i].valor;
                    return true;
                }
            }
            return false;
        }

        public static void DefinirValorGatilho(DadosIlhaTematica ilha, string idGatilho, int valor)
        {
            if (ilha == null || string.IsNullOrEmpty(idGatilho)) return;
            GarantirListas(ilha);
            for (int i = 0; i < ilha.gatilhos.Count; i++)
            {
                if (string.Equals(ilha.gatilhos[i].id, idGatilho, StringComparison.Ordinal))
                {
                    ilha.gatilhos[i] = new ValorGatilho { id = idGatilho, valor = valor };
                    return;
                }
            }
            ilha.gatilhos.Add(new ValorGatilho { id = idGatilho, valor = valor });
        }

        public static bool TentarObterPassoSequencia(DadosIlhaTematica ilha, string idPuzzle, out int passo)
        {
            return TentarObterValorGatilho(ilha, ChaveProgressoSequencia(idPuzzle), out passo);
        }

        public static void DefinirPassoSequencia(DadosIlhaTematica ilha, string idPuzzle, int passo)
        {
            string chave = ChaveProgressoSequencia(idPuzzle);
            if (string.IsNullOrEmpty(chave)) return;
            DefinirValorGatilho(ilha, chave, Math.Max(0, passo));
        }

        /// <summary>
        /// Restaura o passo de uma sequência na lógica a partir do save da ilha:
        /// usa o valor salvo explicitamente ou, em saves antigos sem a chave, reconstrói pelos gatilhos ativos em ordem.
        /// </summary>
        public static void RestaurarProgressoSequencia(LogicaPuzzle logica, DadosIlhaTematica ilha, string idPuzzle)
        {
            if (logica == null || logica.Resolvido || logica.Tipo != TipoCondicaoPuzzle.Sequencia) return;
            if (ilha != null && TentarObterPassoSequencia(ilha, idPuzzle, out int passoSalvo))
                logica.RestaurarPassoSequencia(passoSalvo);
            else
                logica.ReconstruirPassoSequencia();
        }

        public static bool ColecionavelColetado(DadosIlhaTematica ilha, string idColecionavel)
        {
            if (ilha?.colecionaveis == null || string.IsNullOrEmpty(idColecionavel)) return false;
            return Contem(ilha.colecionaveis, idColecionavel);
        }

        public static bool RegistrarColecionavel(DadosIlhaTematica ilha, string idColecionavel)
        {
            if (ilha == null || string.IsNullOrEmpty(idColecionavel)) return false;
            GarantirListas(ilha);
            if (Contem(ilha.colecionaveis, idColecionavel)) return false;
            ilha.colecionaveis.Add(idColecionavel);
            return true;
        }

        public static bool AprenderReceita(EstadoJogo estado, string idReceita)
        {
            if (estado == null || string.IsNullOrEmpty(idReceita)) return false;
            if (estado.receitasConhecidas == null) estado.receitasConhecidas = new List<string>();
            if (Contem(estado.receitasConhecidas, idReceita)) return false;
            estado.receitasConhecidas.Add(idReceita);
            return true;
        }

        private static void GarantirListas(DadosIlhaTematica ilha)
        {
            if (ilha.coletados == null) ilha.coletados = new List<string>();
            if (ilha.puzzlesResolvidos == null) ilha.puzzlesResolvidos = new List<string>();
            if (ilha.gatilhos == null) ilha.gatilhos = new List<ValorGatilho>();
            if (ilha.colecionaveis == null) ilha.colecionaveis = new List<string>();
        }

        private static bool Contem(List<string> lista, string id)
        {
            for (int i = 0; i < lista.Count; i++)
            {
                if (string.Equals(lista[i], id, StringComparison.Ordinal)) return true;
            }
            return false;
        }
    }
}
