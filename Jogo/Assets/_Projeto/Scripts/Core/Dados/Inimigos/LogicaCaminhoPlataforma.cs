using System;
using System.Collections.Generic;

namespace Jogo.Core
{
    /// <summary>Célula na grade 3D da plataforma (x, andar, z).</summary>
    public readonly struct CelulaAndar : IEquatable<CelulaAndar>
    {
        public readonly int x;
        public readonly int andar;
        public readonly int z;

        public CelulaAndar(int x, int andar, int z)
        {
            this.x = x;
            this.andar = andar;
            this.z = z;
        }

        public bool Equals(CelulaAndar outro) => x == outro.x && andar == outro.andar && z == outro.z;
        public override bool Equals(object obj) => obj is CelulaAndar outro && Equals(outro);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = x;
                hash = (hash * 397) ^ andar;
                hash = (hash * 397) ^ z;
                return hash;
            }
        }

        public static bool operator ==(CelulaAndar a, CelulaAndar b) => a.Equals(b);
        public static bool operator !=(CelulaAndar a, CelulaAndar b) => !a.Equals(b);

        public override string ToString() => $"({x}, a:{andar}, {z})";
    }

    public enum EstadoCaminhoPlataforma
    {
        Inalcancavel = 0,
        Livre = 1,
        Bloqueado = 2
    }

    public enum TipoObstaculoCaminho
    {
        Nenhum = 0,
        Peca = 1,
        Estacao = 2
    }

    /// <summary>Primeiro obstáculo no caminho ótimo até o destino (peça de borda ou estação).</summary>
    public readonly struct ObstaculoCaminho
    {
        public readonly TipoObstaculoCaminho tipo;
        /// <summary>Id da peça a destruir (0 quando é estação ou nenhum).</summary>
        public readonly int idPeca;
        /// <summary>Posição canônica da peça (x, andar, z) ou célula da estação.</summary>
        public readonly CelulaAndar celula;
        /// <summary>Lado canônico (0 = +Z, 1 = +X) quando é peça de borda; -1 caso contrário.</summary>
        public readonly int lado;
        /// <summary>Célula caminhável imediatamente anterior ao obstáculo, de onde atacar.</summary>
        public readonly CelulaAndar celulaAntes;

        public ObstaculoCaminho(TipoObstaculoCaminho tipo, int idPeca, CelulaAndar celula, int lado, CelulaAndar celulaAntes)
        {
            this.tipo = tipo;
            this.idPeca = idPeca;
            this.celula = celula;
            this.lado = lado;
            this.celulaAntes = celulaAntes;
        }
    }

    /// <summary>Resultado da busca de caminho na grade 3D da jangada.</summary>
    public readonly struct ResultadoCaminhoPlataforma
    {
        public readonly EstadoCaminhoPlataforma estado;
        /// <summary>Passos do caminho devolvido na lista (até o destino ou até o primeiro obstáculo).</summary>
        public readonly int passos;
        /// <summary>Quantidade mínima de obstáculos na rota completa até o destino.</summary>
        public readonly int totalObstaculos;
        public readonly ObstaculoCaminho primeiroObstaculo;
        public readonly ulong versaoMapa;

        public bool TemCaminho => estado != EstadoCaminhoPlataforma.Inalcancavel;
        public bool Livre => estado == EstadoCaminhoPlataforma.Livre;

        public ResultadoCaminhoPlataforma(
            EstadoCaminhoPlataforma estado,
            int passos,
            int totalObstaculos,
            ObstaculoCaminho primeiroObstaculo,
            ulong versaoMapa)
        {
            this.estado = estado;
            this.passos = passos;
            this.totalObstaculos = totalObstaculos;
            this.primeiroObstaculo = primeiroObstaculo;
            this.versaoMapa = versaoMapa;
        }
    }

    /// <summary>
    /// Busca de caminho A* em vetores pré-alocados sobre a grade 3D da jangada (V2-04).
    /// Minimiza primeiro o número de obstáculos a destruir e depois o número de passos.
    /// Zero alocação após aquecimento; guarda uma versão do mapa para evitar recálculos desnecessários.
    /// </summary>
    public sealed class LogicaCaminhoPlataforma
    {
        /// <summary>Margem acima de <see cref="MedidasJangada.MaximoLado"/> (12) para acomodar bordas extremas.</summary>
        public const int LadoMaximoGrade = 16;
        private const int TotalAndares = MedidasJangada.MaximoAndares;
        private const int CapacidadeNos = LadoMaximoGrade * LadoMaximoGrade * TotalAndares;

        private const ulong FnvOffset = 14695981039346656037UL;
        private const ulong FnvPrime = 1099511628211UL;

        // Direções canônicas de giro/movimento: 0 = +Z, 1 = +X, 2 = -Z, 3 = -X.
        private static readonly int[] DirX = { 0, 1, 0, -1 };
        private static readonly int[] DirZ = { 1, 0, -1, 0 };

        private readonly int[] heap = new int[CapacidadeNos];
        private readonly int[] posNoHeap = new int[CapacidadeNos];
        private readonly int[] gObstaculos = new int[CapacidadeNos];
        private readonly int[] gPassos = new int[CapacidadeNos];
        private readonly long[] fCusto = new long[CapacidadeNos];
        private readonly int[] pai = new int[CapacidadeNos];
        private readonly int[] carimboAberto = new int[CapacidadeNos];
        private readonly int[] carimboFechado = new int[CapacidadeNos];
        private readonly ObstaculoCaminho[] obstaculoEntrada = new ObstaculoCaminho[CapacidadeNos];
        private readonly CelulaAndar[] reconstrucao = new CelulaAndar[CapacidadeNos];
        private readonly int[] reconstrucaoIndices = new int[CapacidadeNos];
        private readonly List<CelulaAndar> caminhoCache = new List<CelulaAndar>(CapacidadeNos);

        private int carimboAtual = 1;
        private int tamanhoHeap;

        private bool temCache;
        private ulong ultimaVersaoMapa;
        private CelulaAndar ultimaOrigem;
        private CelulaAndar ultimoDestino;
        private ResultadoCaminhoPlataforma ultimoResultado;

        public ulong VersaoMapaAtual => ultimaVersaoMapa;
        public bool TemCacheValido => temCache;

        /// <summary>Invalida o cache para forçar recálculo na próxima consulta.</summary>
        public void InvalidarCache()
        {
            temCache = false;
        }

        /// <summary>Indica se o mapa mudou desde o último cálculo em cache.</summary>
        public bool MapaMudou(MapaConstrucao mapa)
        {
            return !temCache || CalcularVersaoMapa(mapa) != ultimaVersaoMapa;
        }

        /// <summary>
        /// Calcula uma assinatura determinística do estado caminhável do mapa (pisos, estações, bordas, escadas e portas).
        /// Não aloca memória.
        /// </summary>
        public static ulong CalcularVersaoMapa(MapaConstrucao mapa)
        {
            if (mapa == null) return 0UL;
            ulong hash = FnvOffset;
            hash = Misturar(hash, mapa.TemLimites ? 1UL : 0UL);
            if (!mapa.TemLimites) return hash;

            hash = Misturar(hash, (uint)mapa.MinX);
            hash = Misturar(hash, (uint)mapa.MaxX);
            hash = Misturar(hash, (uint)mapa.MinZ);
            hash = Misturar(hash, (uint)mapa.MaxZ);

            int larguraX = mapa.MaxX - mapa.MinX + 1;
            int larguraZ = mapa.MaxZ - mapa.MinZ + 1;

            if (larguraX > 0 && larguraZ > 0 && larguraX <= LadoMaximoGrade && larguraZ <= LadoMaximoGrade)
            {
                for (int x = mapa.MinX; x <= mapa.MaxX; x++)
                {
                    for (int z = mapa.MinZ; z <= mapa.MaxZ; z++)
                    {
                        uint mascara = 0;
                        for (int a = 0; a < TotalAndares; a++)
                        {
                            if (mapa.TemPiso(x, a, z)) mascara |= 1U << (a * 2);
                            if (mapa.TemEstacao(x, a, z)) mascara |= 1U << (a * 2 + 1);
                        }
                        if (mascara != 0)
                        {
                            hash = Misturar(hash, (uint)x);
                            hash = Misturar(hash, (uint)z);
                            hash = Misturar(hash, mascara);
                        }
                    }
                }
            }
            else
            {
                var celulas = mapa.Dados.celulas;
                hash = Misturar(hash, (uint)celulas.Count);
                for (int i = 0; i < celulas.Count; i++)
                {
                    CelulaJangada c = celulas[i];
                    if (c == null) continue;
                    hash = Misturar(hash, (uint)c.x);
                    hash = Misturar(hash, (uint)c.z);
                }

                var estacoes = mapa.Dados.estacoes;
                hash = Misturar(hash, (uint)estacoes.Count);
                for (int i = 0; i < estacoes.Count; i++)
                {
                    DadosEstacao e = estacoes[i];
                    if (e == null) continue;
                    hash = Misturar(hash, (uint)e.x);
                    hash = Misturar(hash, (uint)e.andar);
                    hash = Misturar(hash, (uint)e.z);
                }
            }

            var pecas = mapa.Dados.pecas;
            hash = Misturar(hash, (uint)pecas.Count);
            for (int i = 0; i < pecas.Count; i++)
            {
                PecaConstruida p = pecas[i];
                if (p == null) continue;
                hash = Misturar(hash, (uint)p.id);
                hash = Misturar(hash, (uint)p.x);
                hash = Misturar(hash, (uint)p.andar);
                hash = Misturar(hash, (uint)p.z);
                hash = Misturar(hash, (uint)p.lado);
                hash = Misturar(hash, (uint)p.giro);
                hash = Misturar(hash, p.aberta ? 1UL : 0UL);
                hash = MisturarTexto(hash, p.tipo);
            }

            return hash;
        }

        /// <summary>
        /// Calcula (ou reutiliza do cache quando a versão do mapa, origem e destino são iguais) o caminho na grade 3D.
        /// </summary>
        public ResultadoCaminhoPlataforma Calcular(
            MapaConstrucao mapa,
            CelulaAndar origem,
            CelulaAndar destino,
            List<CelulaAndar> caminho,
            bool forcarRecalculo = false)
        {
            ulong versao = CalcularVersaoMapa(mapa);

            if (!forcarRecalculo &&
                temCache &&
                versao == ultimaVersaoMapa &&
                origem.Equals(ultimaOrigem) &&
                destino.Equals(ultimoDestino))
            {
                CopiarCachePara(caminho);
                return ultimoResultado;
            }

            ResultadoCaminhoPlataforma resultado = ExecutarBusca(mapa, origem, destino, versao);
            ultimaVersaoMapa = versao;
            ultimaOrigem = origem;
            ultimaDestino = destino;
            ultimoResultado = resultado;
            temCache = true;

            CopiarCachePara(caminho);
            return resultado;
        }

        private void CopiarCachePara(List<CelulaAndar> destinoLista)
        {
            if (destinoLista == null) return;
            destinoLista.Clear();
            for (int i = 0; i < caminhoCache.Count; i++)
                destinoLista.Add(caminhoCache[i]);
        }

        private ResultadoCaminhoPlataforma ExecutarBusca(MapaConstrucao mapa, CelulaAndar origem, CelulaAndar destino, ulong versao)
        {
            caminhoCache.Clear();

            if (mapa == null || !mapa.TemLimites)
                return new ResultadoCaminhoPlataforma(EstadoCaminhoPlataforma.Inalcancavel, 0, 0, default, versao);

            if (!AndarValido(origem.andar) || !AndarValido(destino.andar))
                return new ResultadoCaminhoPlataforma(EstadoCaminhoPlataforma.Inalcancavel, 0, 0, default, versao);

            if (!mapa.TemPiso(origem.x, origem.andar, origem.z) || !mapa.TemPiso(destino.x, destino.andar, destino.z))
                return new ResultadoCaminhoPlataforma(EstadoCaminhoPlataforma.Inalcancavel, 0, 0, default, versao);

            if (origem.Equals(destino))
            {
                caminhoCache.Add(origem);
                return new ResultadoCaminhoPlataforma(EstadoCaminhoPlataforma.Livre, 0, 0, default, versao);
            }

            int baseX = mapa.MinX;
            int baseZ = mapa.MinZ;
            int larguraX = mapa.MaxX - baseX + 1;
            int larguraZ = mapa.MaxZ - baseZ + 1;

            if (larguraX <= 0 || larguraZ <= 0 || larguraX > LadoMaximoGrade || larguraZ > LadoMaximoGrade)
                return new ResultadoCaminhoPlataforma(EstadoCaminhoPlataforma.Inalcancavel, 0, 0, default, versao);

            if (origem.x < baseX || origem.x > mapa.MaxX || origem.z < baseZ || origem.z > mapa.MaxZ ||
                destino.x < baseX || destino.x > mapa.MaxX || destino.z < baseZ || destino.z > mapa.MaxZ)
                return new ResultadoCaminhoPlataforma(EstadoCaminhoPlataforma.Inalcancavel, 0, 0, default, versao);

            IniciarCarimbo();

            int idxOrigem = Indice(origem.x, origem.andar, origem.z, baseX, baseZ, larguraX, larguraZ);
            int idxDestino = Indice(destino.x, destino.andar, destino.z, baseX, baseZ, larguraX, larguraZ);

            gObstaculos[idxOrigem] = 0;
            gPassos[idxOrigem] = 0;
            fCusto[idxOrigem] = Heuristica(origem.x, origem.andar, origem.z, destino);
            pai[idxOrigem] = -1;
            obstaculoEntrada[idxOrigem] = default;
            InserirOuAtualizarHeap(idxOrigem);

            bool encontrou = false;

            while (tamanhoHeap > 0)
            {
                int u = RetirarMenorHeap();
                if (u == idxDestino)
                {
                    encontrou = true;
                    break;
                }

                Decodificar(u, baseX, baseZ, larguraX, larguraZ, out int ux, out int ua, out int uz);
                var celulaU = new CelulaAndar(ux, ua, uz);
                PecaConstruida escadaU = mapa.Escada(ux, ua, uz);
                bool uEhRampa = escadaU != null && escadaU.tipo == TiposPeca.Escada;

                if (uEhRampa)
                {
                    int giro = NormalizarGiro(escadaU.giro);
                    int rdx = DirX[giro];
                    int rdz = DirZ[giro];

                    // 1) Sair pela entrada baixa da rampa (-dir) no mesmo andar.
                    AvaliarHorizontal(mapa, u, celulaU, ux - rdx, ua, uz - rdz, -rdx, -rdz,
                        baseX, baseZ, larguraX, larguraZ, destino);

                    // 2) Subir pela rampa para o desembarque no andar superior.
                    if (ua + 1 < TotalAndares)
                    {
                        AvaliarSubidaEscada(mapa, u, celulaU, ux + rdx, ua + 1, uz + rdz, rdx, rdz,
                            baseX, baseZ, larguraX, larguraZ, destino);
                    }
                }
                else
                {
                    // 1) Quatro vizinhos horizontais no mesmo andar.
                    for (int d = 0; d < 4; d++)
                    {
                        int dx = DirX[d];
                        int dz = DirZ[d];
                        AvaliarHorizontal(mapa, u, celulaU, ux + dx, ua, uz + dz, dx, dz,
                            baseX, baseZ, larguraX, larguraZ, destino);
                    }

                    // 2) Escada de mão sobe verticalmente para o desembarque no andar superior.
                    if (escadaU != null && escadaU.tipo == TiposPeca.EscadaMao && ua + 1 < TotalAndares)
                    {
                        int giro = NormalizarGiro(escadaU.giro);
                        int edx = DirX[giro];
                        int edz = DirZ[giro];
                        AvaliarSubidaEscada(mapa, u, celulaU, ux + edx, ua + 1, uz + edz, edx, edz,
                            baseX, baseZ, larguraX, larguraZ, destino);
                    }
                }

                // 3) Descer por qualquer escada (rampa ou escada de mão) cujo desembarque seja celulaU.
                if (ua > 0)
                {
                    for (int giro = 0; giro < 4; giro++)
                    {
                        int edx = DirX[giro];
                        int edz = DirZ[giro];
                        int vx = ux - edx;
                        int vz = uz - edz;
                        int va = ua - 1;
                        if (vx < baseX || vx > mapa.MaxX || vz < baseZ || vz > mapa.MaxZ) continue;
                        if (!mapa.TemPiso(vx, va, vz)) continue;

                        PecaConstruida escadaV = mapa.Escada(vx, va, vz);
                        if (escadaV == null) continue;
                        if (escadaV.tipo != TiposPeca.Escada && escadaV.tipo != TiposPeca.EscadaMao) continue;
                        if (NormalizarGiro(escadaV.giro) != giro) continue;

                        // Borda no andar de desembarque (ua) entre celulaU e a célula acima da escada (vx, ua, vz).
                        PecaConstruida pecaBorda = BordaBloqueadora(mapa, ux, ua, uz, -edx, -edz);
                        bool estacaoBloqueia = mapa.TemEstacao(vx, va, vz);

                        int deltaObs = (pecaBorda != null ? 1 : 0) + (estacaoBloqueia ? 1 : 0);
                        ObstaculoCaminho obs;
                        if (pecaBorda != null)
                        {
                            obs = new ObstaculoCaminho(
                                TipoObstaculoCaminho.Peca,
                                pecaBorda.id,
                                new CelulaAndar(pecaBorda.x, pecaBorda.andar, pecaBorda.z),
                                pecaBorda.lado,
                                celulaU);
                        }
                        else if (estacaoBloqueia)
                        {
                            obs = new ObstaculoCaminho(
                                TipoObstaculoCaminho.Estacao,
                                0,
                                new CelulaAndar(vx, va, vz),
                                -1,
                                celulaU);
                        }
                        else
                        {
                            obs = default;
                        }

                        int v = Indice(vx, va, vz, baseX, baseZ, larguraX, larguraZ);
                        RelaxarAresta(u, v, deltaObs, obs, vx, va, vz, destino);
                    }
                }
            }

            if (!encontrou)
                return new ResultadoCaminhoPlataforma(EstadoCaminhoPlataforma.Inalcancavel, 0, 0, default, versao);

            return ReconstruirResultado(idxDestino, baseX, baseZ, larguraX, larguraZ, versao);
        }

        private void AvaliarHorizontal(
            MapaConstrucao mapa,
            int u,
            CelulaAndar celulaU,
            int vx,
            int va,
            int vz,
            int dx,
            int dz,
            int baseX,
            int baseZ,
            int larguraX,
            int larguraZ,
            CelulaAndar destino)
        {
            if (vx < baseX || vx > mapa.MaxX || vz < baseZ || vz > mapa.MaxZ) return;
            if (!mapa.TemPiso(vx, va, vz)) return;

            // Uma rampa só aceita entrada pelo seu lado baixo (movimento no mesmo sentido da subida).
            PecaConstruida escadaV = mapa.Escada(vx, va, vz);
            if (escadaV != null && escadaV.tipo == TiposPeca.Escada)
            {
                int giroV = NormalizarGiro(escadaV.giro);
                if (DirX[giroV] != dx || DirZ[giroV] != dz) return;
            }

            PecaConstruida pecaBorda = BordaBloqueadora(mapa, celulaU.x, va, celulaU.z, dx, dz);
            bool estacaoBloqueia = mapa.TemEstacao(vx, va, vz);

            int deltaObs = (pecaBorda != null ? 1 : 0) + (estacaoBloqueia ? 1 : 0);
            ObstaculoCaminho obs;
            if (pecaBorda != null)
            {
                obs = new ObstaculoCaminho(
                    TipoObstaculoCaminho.Peca,
                    pecaBorda.id,
                    new CelulaAndar(pecaBorda.x, pecaBorda.andar, pecaBorda.z),
                    pecaBorda.lado,
                    celulaU);
            }
            else if (estacaoBloqueia)
            {
                obs = new ObstaculoCaminho(
                    TipoObstaculoCaminho.Estacao,
                    0,
                    new CelulaAndar(vx, va, vz),
                    -1,
                    celulaU);
            }
            else
            {
                obs = default;
            }

            int v = Indice(vx, va, vz, baseX, baseZ, larguraX, larguraZ);
            RelaxarAresta(u, v, deltaObs, obs, vx, va, vz, destino);
        }

        private void AvaliarSubidaEscada(
            MapaConstrucao mapa,
            int u,
            CelulaAndar celulaU,
            int vx,
            int va,
            int vz,
            int edx,
            int edz,
            int baseX,
            int baseZ,
            int larguraX,
            int larguraZ,
            CelulaAndar destino)
        {
            if (vx < baseX || vx > mapa.MaxX || vz < baseZ || vz > mapa.MaxZ) return;
            if (!mapa.TemPiso(vx, va, vz)) return;

            // Se o desembarque no andar superior já começa numa rampa, precisa estar alinhado à entrada baixa dela.
            PecaConstruida escadaV = mapa.Escada(vx, va, vz);
            if (escadaV != null && escadaV.tipo == TiposPeca.Escada)
            {
                int giroV = NormalizarGiro(escadaV.giro);
                if (DirX[giroV] != edx || DirZ[giroV] != edz) return;
            }

            // A borda bloqueadora de saída da escada fica no andar de chegada (va), entre a projeção da escada e o desembarque.
            PecaConstruida pecaBorda = BordaBloqueadora(mapa, celulaU.x, va, celulaU.z, edx, edz);
            bool estacaoBloqueia = mapa.TemEstacao(vx, va, vz);

            int deltaObs = (pecaBorda != null ? 1 : 0) + (estacaoBloqueia ? 1 : 0);
            ObstaculoCaminho obs;
            if (pecaBorda != null)
            {
                obs = new ObstaculoCaminho(
                    TipoObstaculoCaminho.Peca,
                    pecaBorda.id,
                    new CelulaAndar(pecaBorda.x, pecaBorda.andar, pecaBorda.z),
                    pecaBorda.lado,
                    celulaU);
            }
            else if (estacaoBloqueia)
            {
                obs = new ObstaculoCaminho(
                    TipoObstaculoCaminho.Estacao,
                    0,
                    new CelulaAndar(vx, va, vz),
                    -1,
                    celulaU);
            }
            else
            {
                obs = default;
            }

            int v = Indice(vx, va, vz, baseX, baseZ, larguraX, larguraZ);
            RelaxarAresta(u, v, deltaObs, obs, vx, va, vz, destino);
        }

        private void RelaxarAresta(
            int u,
            int v,
            int deltaObs,
            in ObstaculoCaminho obs,
            int vx,
            int va,
            int vz,
            CelulaAndar destino)
        {
            if (carimboFechado[v] == carimboAtual) return;

            int novoObs = gObstaculos[u] + deltaObs;
            int novoPassos = gPassos[u] + 1;

            if (carimboAberto[v] == carimboAtual)
            {
                if (novoObs > gObstaculos[v] || (novoObs == gObstaculos[v] && novoPassos >= gPassos[v]))
                    return;
            }

            gObstaculos[v] = novoObs;
            gPassos[v] = novoPassos;
            fCusto[v] = ((long)novoObs << 32) | (uint)(novoPassos + Heuristica(vx, va, vz, destino));
            pai[v] = u;
            obstaculoEntrada[v] = obs;
            InserirOuAtualizarHeap(v);
        }

        private ResultadoCaminhoPlataforma ReconstruirResultado(
            int idxDestino,
            int baseX,
            int baseZ,
            int larguraX,
            int larguraZ,
            ulong versao)
        {
            int totalObstaculos = gObstaculos[idxDestino];
            int tamanho = 0;
            int atual = idxDestino;

            while (atual >= 0)
            {
                Decodificar(atual, baseX, baseZ, larguraX, larguraZ, out int x, out int a, out int z);
                reconstrucao[tamanho] = new CelulaAndar(x, a, z);
                reconstrucaoIndices[tamanho] = atual;
                tamanho++;
                atual = pai[atual];
            }

            if (totalObstaculos == 0)
            {
                for (int i = tamanho - 1; i >= 0; i--)
                    caminhoCache.Add(reconstrucao[i]);

                return new ResultadoCaminhoPlataforma(
                    EstadoCaminhoPlataforma.Livre,
                    caminhoCache.Count - 1,
                    0,
                    default,
                    versao);
            }

            // Encontra o primeiro obstáculo na direção origem -> destino (de tamanho-2 até 0).
            ObstaculoCaminho primeiro = default;
            int indicePrimeiroObstaculo = -1;
            for (int i = tamanho - 2; i >= 0; i--)
            {
                int no = reconstrucaoIndices[i];
                if (obstaculoEntrada[no].tipo != TipoObstaculoCaminho.Nenhum)
                {
                    primeiro = obstaculoEntrada[no];
                    indicePrimeiroObstaculo = i;
                    break;
                }
            }

            // Copia do início até a célula imediatamente anterior ao obstáculo.
            int limite = indicePrimeiroObstaculo >= 0 ? indicePrimeiroObstaculo + 1 : 0;
            for (int i = tamanho - 1; i >= limite; i--)
                caminhoCache.Add(reconstrucao[i]);

            return new ResultadoCaminhoPlataforma(
                EstadoCaminhoPlataforma.Bloqueado,
                Math.Max(0, caminhoCache.Count - 1),
                totalObstaculos,
                primeiro,
                versao);
        }

        /// <summary>
        /// Devolve a peça da borda entre (x, andar, z) e (x + dx, andar, z + dz) se ela bloquear passagem; null caso contrário.
        /// </summary>
        public static PecaConstruida BordaBloqueadora(MapaConstrucao mapa, int x, int andar, int z, int dx, int dz)
        {
            int bx = x;
            int bz = z;
            int lado;
            if (dz == 1) lado = 0;
            else if (dx == 1) lado = 1;
            else if (dz == -1) { bz = z - 1; lado = 0; }
            else { bx = x - 1; lado = 1; }

            PecaConstruida peca = mapa.Borda(bx, andar, bz, lado);
            if (peca == null) return null;
            if (peca.tipo == TiposPeca.Porta && peca.aberta) return null;
            return peca;
        }

        private void IniciarCarimbo()
        {
            tamanhoHeap = 0;
            carimboAtual++;
            if (carimboAtual == int.MaxValue)
            {
                Array.Clear(carimboAberto, 0, CapacidadeNos);
                Array.Clear(carimboFechado, 0, CapacidadeNos);
                carimboAtual = 1;
            }
        }

        private void InserirOuAtualizarHeap(int no)
        {
            if (carimboAberto[no] != carimboAtual)
            {
                carimboAberto[no] = carimboAtual;
                posNoHeap[no] = tamanhoHeap;
                heap[tamanhoHeap] = no;
                tamanhoHeap++;
            }
            SubirNoHeap(posNoHeap[no]);
        }

        private int RetirarMenorHeap()
        {
            int raiz = heap[0];
            tamanhoHeap--;
            if (tamanhoHeap > 0)
            {
                int ultimo = heap[tamanhoHeap];
                heap[0] = ultimo;
                posNoHeap[ultimo] = 0;
                DescerNoHeap(0);
            }
            posNoHeap[raiz] = -1;
            carimboFechado[raiz] = carimboAtual;
            return raiz;
        }

        private void SubirNoHeap(int pos)
        {
            int no = heap[pos];
            long f = fCusto[no];
            while (pos > 0)
            {
                int p = (pos - 1) >> 1;
                int noPai = heap[p];
                if (f >= fCusto[noPai]) break;
                heap[pos] = noPai;
                posNoHeap[noPai] = pos;
                pos = p;
            }
            heap[pos] = no;
            posNoHeap[no] = pos;
        }

        private void DescerNoHeap(int pos)
        {
            int no = heap[pos];
            long f = fCusto[no];
            int metade = tamanhoHeap >> 1;
            while (pos < metade)
            {
                int esq = (pos << 1) + 1;
                int dir = esq + 1;
                int menor = esq;
                if (dir < tamanhoHeap && fCusto[heap[dir]] < fCusto[heap[esq]])
                    menor = dir;
                int noMenor = heap[menor];
                if (f <= fCusto[noMenor]) break;
                heap[pos] = noMenor;
                posNoHeap[noMenor] = pos;
                pos = menor;
            }
            heap[pos] = no;
            posNoHeap[no] = pos;
        }

        private static int Heuristica(int x, int a, int z, CelulaAndar destino)
        {
            int horiz = Math.Abs(x - destino.x) + Math.Abs(z - destino.z);
            int vert = Math.Abs(a - destino.andar);
            return horiz > vert ? horiz : vert;
        }

        private static int Indice(int x, int a, int z, int baseX, int baseZ, int larguraX, int larguraZ) =>
            ((a * larguraZ + (z - baseZ)) * larguraX) + (x - baseX);

        private static void Decodificar(int indice, int baseX, int baseZ, int larguraX, int larguraZ,
            out int x, out int a, out int z)
        {
            int plano = larguraX * larguraZ;
            a = indice / plano;
            int resto = indice - a * plano;
            int iz = resto / larguraX;
            int ix = resto - iz * larguraX;
            x = baseX + ix;
            z = baseZ + iz;
        }

        private static bool AndarValido(int andar) => andar >= 0 && andar < TotalAndares;

        private static int NormalizarGiro(int giro)
        {
            int g = giro % 4;
            return g < 0 ? g + 4 : g;
        }

        private static ulong Misturar(ulong hash, ulong valor)
        {
            hash ^= valor;
            hash *= FnvPrime;
            return hash;
        }

        private static ulong MisturarTexto(ulong hash, string texto)
        {
            if (string.IsNullOrEmpty(texto)) return Misturar(hash, 0UL);
            hash = Misturar(hash, (uint)texto.Length);
            for (int i = 0; i < texto.Length; i++)
                hash = Misturar(hash, texto[i]);
            return hash;
        }
    }
}
