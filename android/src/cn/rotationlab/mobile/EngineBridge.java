package cn.rotationlab.mobile;

import android.app.Activity;
import android.os.Handler;
import android.os.Looper;
import android.webkit.JavascriptInterface;
import android.webkit.WebView;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStreamReader;
import java.io.Reader;
import java.lang.ref.WeakReference;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.security.MessageDigest;
import java.util.Arrays;
import java.util.List;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.function.IntConsumer;

/**
 * Offline only. Requests and replies are streamed by the WebView's bridge thread.
 * The UI can cancel a running process without waiting for the WebView or disk I/O.
 * Imported plans supply data only, never command lines, program names or paths.
 */
public final class EngineBridge {
    private static final int CHUNK = 65536;
    private static final int MIB = 1024 * 1024;
    private static final int MAX_INPUT = 32 * MIB;
    private static final int MAX_OUTPUT = 96 * MIB;
    private static final String CANCELLED = "!模拟已取消";
    private static final List<String> INPUTS = Arrays.asList(
            "stdin", "config.txt", "blueprints.json", "query.json");
    private static final List<String> OUTPUTS = Arrays.asList(
            "stdout", "stderr", "sample.json", "stats.json", "spatial.json",
            "sample.json.inputs", "sample.json.trace", "sample.json.encounter", "sample.json.decisions");

    private final File engine;
    private final File cache;
    private final ExecutorService worker = Executors.newSingleThreadExecutor();
    private IntConsumer wake;
    private volatile Session current;
    private volatile boolean closed;
    private int counter;

    public EngineBridge(Activity activity, WebView webView) {
        this(new File(activity.getApplicationInfo().nativeLibraryDir, "librotation.so"), activity.getCacheDir());
        // Detached WebViews may throttle timers. Send only a numeric wake-up on
        // the main thread, never results, imported data or executable snippets.
        WeakReference<WebView> reference = new WeakReference<>(webView);
        Handler main = new Handler(Looper.getMainLooper());
        wake = token -> main.post(() -> {
            WebView view = reference.get();
            Session s = current;
            if (!closed && view != null && s != null && s.token == token)
                view.evaluateJavascript("window.dispatchEvent(new CustomEvent('rotation-end',{detail:"
                        + token + "}))", null);
        });
    }

    EngineBridge(File runner, File scratch) {
        engine = runner;
        cache = scratch;
    }

    private static final class Session {
        final int token;
        volatile boolean cancelled;
        volatile Process process;
        volatile String status = "";
        File dir;
        int bytes;
        int hashBytes;
        MessageDigest hash;
        Reader reader;
        String reading;

        Session(int token) { this.token = token; }

        void cancel() {
            cancelled = true;
            Process p = process;
            if (p != null) p.destroyForcibly();
        }

        void closeReader() {
            if (reader != null) {
                try { reader.close(); } catch (IOException ignored) {}
                reader = null;
                reading = null;
            }
        }

        void clear() throws IOException {
            closeReader();
            if (dir != null) {
                for (String name : INPUTS) Files.deleteIfExists(new File(dir, name).toPath());
                for (String name : OUTPUTS) Files.deleteIfExists(new File(dir, name).toPath());
            }
            bytes = 0;
            status = "";
        }

        void dispose() {
            try {
                clear();
                if (dir != null) Files.deleteIfExists(dir.toPath());
            } catch (IOException ignored) {
                // The directory is confined to the app cache, never shared storage.
            }
        }
    }

    @JavascriptInterface
    public synchronized int begin() {
        if (closed || current != null) return 0;
        if (++counter <= 0) counter = 1;
        current = new Session(counter);
        return counter;
    }

    private Session active(int token) {
        Session s = current;
        return !closed && s != null && s.token == token && !s.cancelled ? s : null;
    }

    @JavascriptInterface
    public String reset(int token) {
        Session s = active(token);
        if (s == null) return CANCELLED;
        synchronized (s) {
            if ("pending".equals(s.status)) return "!请等待上一次模拟完成";
            try {
                s.clear();
                if (s.dir == null) s.dir = Files.createTempDirectory(cache.toPath(), "rotation-").toFile();
                return "";
            } catch (IOException e) {
                return "!无法准备模拟目录，请检查设备可用空间";
            }
        }
    }

    @JavascriptInterface
    public String append(int token, String name, String data) {
        Session s = active(token);
        if (s == null) return CANCELLED;
        synchronized (s) {
            if (s.dir == null || !s.status.isEmpty() || !INPUTS.contains(name)
                    || data == null || data.length() > CHUNK) return "!模拟输入格式无效";
            byte[] part = data.getBytes(StandardCharsets.UTF_8);
            s.bytes += part.length;
            if (s.bytes > MAX_INPUT) return "!模拟输入超过 32 MiB，请精简方案或蓝图";
            try (FileOutputStream out = new FileOutputStream(new File(s.dir, name), true)) {
                out.write(part);
                return "";
            } catch (IOException e) {
                return "!无法准备模拟数据，请检查设备可用空间";
            }
        }
    }

    @JavascriptInterface
    public synchronized String launch(int token, final String operation) {
        final Session s = active(token);
        if (s == null) return CANCELLED;
        if (!"run".equals(operation) && !"eval".equals(operation) && !"rules".equals(operation) && !"live".equals(operation))
            return "!不支持的模拟操作";
        if (s.dir == null || !s.status.isEmpty() || !new File(s.dir, "stdin").isFile())
            return "!缺少模拟输入";
        s.status = "pending";
        worker.execute(() -> {
            String status;
            try {
                status = execute(s, operation);
            } catch (InterruptedException e) {
                Thread.currentThread().interrupt();
                status = CANCELLED;
            } catch (IOException | RuntimeException e) {
                status = "!引擎启动或读写失败，请核对安装包、系统架构和可用空间";
            } finally {
                Process p = s.process;
                if (p != null && p.isAlive()) p.destroyForcibly();
                s.process = null;
            }
            s.status = s.cancelled ? CANCELLED : status;
            if (!closed && wake != null) wake.accept(s.token);
        });
        return "";
    }

    private String execute(Session s, String operation) throws IOException, InterruptedException {
        if (s.cancelled) return CANCELLED;
        if (!engine.canExecute()) return "!缺少本机架构的引擎，请重新安装完整 APK";
        ProcessBuilder pb = new ProcessBuilder(engine.getAbsolutePath(), operation, "-c", "config.txt");
        pb.directory(s.dir);
        pb.environment().clear();
        pb.environment().put("TMPDIR", s.dir.getAbsolutePath());
        pb.environment().put("GOMAXPROCS", "2");
        pb.environment().put("GOMEMLIMIT", "192MiB");
        pb.environment().put("GOTRACEBACK", "none");
        pb.redirectInput(new File(s.dir, "stdin"));
        pb.redirectOutput(new File(s.dir, "stdout"));
        pb.redirectError(new File(s.dir, "stderr"));
        Process process = pb.start();
        s.process = process;
        long timeout = "rules".equals(operation) ? 15 : "eval".equals(operation) ? 180 : 150;
        long deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(timeout);
        do {
            if (s.cancelled) return CANCELLED;
            if (System.nanoTime() >= deadline) return "!模拟超时，请减少样本数或缩短排轴后重试";
            long bytes = 0;
            for (String name : OUTPUTS) bytes += new File(s.dir, name).length();
            if (bytes > MAX_OUTPUT) return "!本次原始记录超过 96 MiB，请缩短排轴或减少目标";
            if (!process.isAlive()) break;
            process.waitFor(100, TimeUnit.MILLISECONDS);
        } while (true);
        if (process.exitValue() != 0) {
            String detail = diagnostic(s.dir, "stderr");
            if (detail.isEmpty()) detail = diagnostic(s.dir, "stdout");
            return "!模拟失败（引擎退出码 " + process.exitValue() + "）。"
                    + (detail.isEmpty() ? "请缩短排轴或检查输入。" : "\n" + detail);
        }
        StringBuilder status = new StringBuilder("ok");
        for (String name : OUTPUTS)
            if (new File(s.dir, name).isFile()) status.append(' ').append(name);
        return status.toString();
    }

    private static String diagnostic(File dir, String name) throws IOException {
        try (Reader r = new InputStreamReader(new FileInputStream(new File(dir, name)), StandardCharsets.UTF_8)) {
            char[] line = new char[1400];
            int n = r.read(line);
            return n <= 0 ? "" : new String(line, 0, n).replace(dir.getAbsolutePath(), "模拟目录").trim();
        }
    }

    @JavascriptInterface
    public String poll(int token) {
        Session s = current;
        if (s == null || closed || s.token != token) return CANCELLED;
        if ("pending".equals(s.status)) return "pending";
        return s.cancelled ? CANCELLED : s.status;
    }

    // One file at a time, in order. A period marks EOF and a plus prefixes data.
    @JavascriptInterface
    public String next(int token, String name) {
        Session s = active(token);
        if (s == null) return CANCELLED;
        synchronized (s) {
            if (!s.status.startsWith("ok ") || !OUTPUTS.contains(name)
                    || (s.reader != null && !name.equals(s.reading))) return "!读取顺序或输出项无效";
            try {
                if (s.reader == null) {
                    s.reading = name;
                    s.reader = new InputStreamReader(new FileInputStream(new File(s.dir, name)), StandardCharsets.UTF_8);
                }
                char[] data = new char[CHUNK];
                int n = s.reader.read(data, 0, CHUNK - 1);
                if (n < 0) {
                    s.closeReader();
                    return ".";
                }
                if (n > 0 && Character.isHighSurrogate(data[n-1])) {
                    int low = s.reader.read();
                    if (low < 0) throw new IOException();
                    data[n++] = (char) low;
                }
                return "+" + new String(data, 0, n);
            } catch (IOException e) {
                s.closeReader();
                return "!模拟记录不完整，请重新运行";
            }
        }
    }

    // The desktop uses SHA-256 for replay, inventory and blueprint identities.
    @JavascriptInterface
    public String digest(int token, String text, boolean last) {
        Session s = active(token);
        if (s == null) return CANCELLED;
        if (text == null || text.length() > CHUNK) return "!摘要输入无效";
        try {
            if (s.hash == null) s.hash = MessageDigest.getInstance("SHA-256");
            byte[] data = text.getBytes(StandardCharsets.UTF_8);
            s.hashBytes += data.length;
            if (s.hashBytes > MAX_OUTPUT) return "!生成摘要的数据过长";
            s.hash.update(data);
            if (!last) return "";
            byte[] digest = s.hash.digest();
            s.hashBytes = 0;
            StringBuilder hex = new StringBuilder(64);
            for (byte value : digest) hex.append(Integer.toHexString((value & 255) + 256).substring(1));
            return hex.toString();
        } catch (java.security.NoSuchAlgorithmException e) {
            return "!当前系统缺少摘要算法";
        }
    }

    @JavascriptInterface
    public synchronized void release(int token) {
        final Session s = current;
        if (s != null && s.token == token) {
            current = null;
            s.cancel();
            worker.execute(() -> { synchronized (s) { s.dispose(); } });
        }
    }

    public void cancel() {
        Session s = current;
        if (s != null) s.cancel();
    }

    public synchronized void close() {
        if (closed) return;
        closed = true;
        if (current != null) release(current.token);
        worker.shutdown();
    }
}
