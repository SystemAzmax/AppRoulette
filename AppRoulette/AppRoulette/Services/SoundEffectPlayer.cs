using System.Diagnostics;
using Windows.Media.Audio;
using Windows.Media.Render;
using Windows.Storage;

namespace AppRoulette.Services
{
    /// <summary>
    /// 回すときの効果音を鳴らします。
    /// 境目を通るたびに「カチッ」（Sounds\tick.wav）、
    /// 止まったときに「ポーン」（Sounds\finish.wav）を鳴らします。
    /// </summary>
    /// <remarks>
    /// 音は Apple 版の AppRoulette/Sounds と同じファイルです
    /// （Apple 版の tools/generate_sounds.py で作ったもの）。
    /// 続けて鳴らしても遅れがたまらないよう、AudioGraph で鳴らします。
    /// 音の出る機器が無いなどで準備できないときは、ログに記録して鳴らしません。
    /// </remarks>
    public sealed class SoundEffectPlayer : IDisposable
    {
        /// <summary>効果音のファイルを置くフォルダーの名前。</summary>
        private const string SOUNDS_FOLDER_NAME = "Sounds";

        /// <summary>境目を通るたびの「カチッ」のファイル名。</summary>
        private const string TICK_FILE_NAME = "tick.wav";

        /// <summary>止まったときの「ポーン」のファイル名。</summary>
        private const string FINISH_FILE_NAME = "finish.wav";

        /// <summary>「カチッ」を間引く処理。</summary>
        private readonly TickThrottle _tickThrottle =
            new(TickThrottle.MINIMUM_TICK_INTERVAL);

        /// <summary>間引くときに使う、増え続ける時刻。</summary>
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private AudioGraph? _graph;
        private AudioFileInputNode? _tickNode;
        private AudioFileInputNode? _finishNode;

        /// <summary>
        /// 音を鳴らす準備をします。
        /// 準備できないときはログに記録し、以後は何も鳴らしません。
        /// </summary>
        public async Task InitializeAsync()
        {
            try
            {
                var settings = new AudioGraphSettings(
                    AudioRenderCategory.SoundEffects);
                var graphResult = await AudioGraph.CreateAsync(settings);
                if (graphResult.Status != AudioGraphCreationStatus.Success)
                {
                    ApplicationLogger.LogError(
                        "効果音の準備",
                        new InvalidOperationException(
                            $"AudioGraph: {graphResult.Status}"));
                    return;
                }

                var graph = graphResult.Graph;
                var outputResult = await graph.CreateDeviceOutputNodeAsync();
                if (outputResult.Status
                    != AudioDeviceNodeCreationStatus.Success)
                {
                    graph.Dispose();
                    ApplicationLogger.LogError(
                        "効果音の準備",
                        new InvalidOperationException(
                            $"出力: {outputResult.Status}"));
                    return;
                }

                var output = outputResult.DeviceOutputNode;
                _tickNode = await CreateFileNodeAsync(
                    graph, output, TICK_FILE_NAME);
                _finishNode = await CreateFileNodeAsync(
                    graph, output, FINISH_FILE_NAME);
                graph.Start();
                _graph = graph;
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("効果音の準備", ex);
            }
        }

        /// <summary>
        /// 境目を通ったときの「カチッ」を鳴らします。
        /// 前に鳴らしてから間もないときは鳴らしません。
        /// </summary>
        public void PlayTick()
        {
            if (_tickNode is null || !_tickThrottle.TryPass(_clock.Elapsed))
            {
                return;
            }

            // 前の「カチッ」が残っていても、初めから鳴らし直す
            Play(_tickNode);
        }

        /// <summary>
        /// 止まったときの「ポーン」を鳴らします。
        /// </summary>
        public void PlayFinish()
        {
            if (_finishNode is not null)
            {
                Play(_finishNode);
            }
        }

        /// <summary>
        /// 音の部品を片付けます。
        /// </summary>
        public void Dispose()
        {
            _graph?.Dispose();
            _graph = null;
            _tickNode = null;
            _finishNode = null;
        }

        /// <summary>
        /// 効果音のファイルを読み、止めた状態の入力として出力につなぎます。
        /// 読めないときはログに記録し、<c>null</c> を返します。
        /// </summary>
        /// <param name="graph">音の部品。</param>
        /// <param name="output">つなぐ先の出力。</param>
        /// <param name="fileName">効果音のファイル名。</param>
        /// <returns>入力。読めないときは <c>null</c>。</returns>
        private static async Task<AudioFileInputNode?> CreateFileNodeAsync(
            AudioGraph graph,
            AudioDeviceOutputNode output,
            string fileName)
        {
            var path = Path.Combine(
                AppContext.BaseDirectory, SOUNDS_FOLDER_NAME, fileName);
            var file = await StorageFile.GetFileFromPathAsync(path);
            var result = await graph.CreateFileInputNodeAsync(file);
            if (result.Status != AudioFileNodeCreationStatus.Success)
            {
                ApplicationLogger.LogError(
                    "効果音の読み込み",
                    new InvalidOperationException(
                        $"{fileName}: {result.Status}"));
                return null;
            }

            // 作った入力は鳴る状態になっているため、鳴らすときまで止めておく
            var node = result.FileInputNode;
            node.Stop();
            node.AddOutgoingConnection(output);
            return node;
        }

        /// <summary>
        /// 入力を初めから鳴らします。鳴らせないときはログに記録します。
        /// </summary>
        /// <param name="node">鳴らす入力。</param>
        private static void Play(AudioFileInputNode node)
        {
            try
            {
                node.Stop();
                node.Seek(TimeSpan.Zero);
                node.Start();
            }
            catch (Exception ex)
            {
                ApplicationLogger.LogError("効果音の再生", ex);
            }
        }
    }
}
