package cn.rotationlab.mobile;

import android.annotation.SuppressLint;
import android.app.Activity;
import android.net.Uri;
import android.os.Handler;
import android.os.Looper;
import android.webkit.JavascriptInterface;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;

import org.json.JSONObject;

import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.util.Collections;
import java.util.Locale;
import java.util.function.Consumer;
import static cn.rotationlab.mobile.J.*;

/**
 * A non-visual, offline instance of the same JS adapter used by desktop.
 * Never attaches a WebView to the Activity's view hierarchy. Only a numeric
 * request ticket enters evaluateJavascript. User text crosses as bridge data.
 */
final class EngineHost {
    private static final String ORIGIN = "https://rotationlab.invalid/";
    private final Activity activity;
    private final Consumer<String> progress;
    private final Handler main = new Handler(Looper.getMainLooper());
    private final int maxChars = (int) Math.min(24L * 1024 * 1024, Runtime.getRuntime().maxMemory() / 12L);
    private WebView adapter;
    private EngineBridge engine;
    private boolean ready, closed;
    private Runnable loaded;
    private Consumer<String> fault;
    private Consumer<Object> callback;
    private volatile int ticket;
    private volatile String input;
    private volatile StringBuilder output;
    private final Runnable bootTimeout = () -> failed("未能启动本地计算组件。请检查系统 WebView 是否可用。");
    private final Runnable timeout = () -> {
        if (callback == null) return;
        cancel();
        failed("本次计算超时，请减少样本次数或缩短排轴后重试。");
    };

    EngineHost(Activity activity, Consumer<String> progress) {
        this.activity = activity;
        this.progress = progress;
    }

    @SuppressLint({"SetJavaScriptEnabled", "AddJavascriptInterface"})
    void open(Runnable loaded, Consumer<String> fault) {
        this.loaded = loaded;
        this.fault = fault;
        try {
            WebView view = new WebView(activity);
            adapter = view;
            WebSettings s = view.getSettings();
            s.setAllowFileAccess(false);
            s.setAllowContentAccess(false);
            s.setAllowFileAccessFromFileURLs(false);
            s.setAllowUniversalAccessFromFileURLs(false);
            s.setDomStorageEnabled(false);
            s.setJavaScriptCanOpenWindowsAutomatically(false);
            s.setBlockNetworkLoads(true);
            s.setCacheMode(WebSettings.LOAD_NO_CACHE);
            s.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
            s.setJavaScriptEnabled(true);
            view.setWebViewClient(new WebViewClient() {
                @Override public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest req) {
                    return true;
                }
                @Override public WebResourceResponse shouldInterceptRequest(WebView v, WebResourceRequest req) {
                    Uri uri = req.getUrl();
                    String path = uri.getPath();
                    if ("GET".equals(req.getMethod()) && "https".equals(uri.getScheme()) &&
                            "rotationlab.invalid".equals(uri.getEncodedAuthority()) && path != null &&
                            uri.getQuery() == null && path.matches("/[A-Za-z0-9_./-]+") && !path.contains("..") &&
                            (path.equals("/index.html") || path.endsWith(".js") || path.endsWith(".json"))) {
                        String mime = path.endsWith(".js") ? "application/javascript" :
                                path.endsWith(".json") ? "application/json" : "text/html";
                        try { return new WebResourceResponse(mime, "UTF-8", activity.getAssets().open(path.substring(1))); }
                        catch (IOException ignored) {}
                    }
                    return new WebResourceResponse("text/plain", "UTF-8", 403, "Blocked", Collections.emptyMap(),
                            new ByteArrayInputStream(new byte[0]));
                }
                @Override public boolean onRenderProcessGone(WebView v, RenderProcessGoneDetail detail) {
                    if (!closed) {
                        ready = false;
                        v.destroy();
                        adapter = null;
                        engine.close();
                        engine = null;
                        failed("计算组件已关闭。草稿仍保留，请重新启动计算组件。");
                    }
                    return true;
                }
            });
            engine = new EngineBridge(activity, view);
            view.addJavascriptInterface(engine, "BattleNative");
            view.addJavascriptInterface(new Sink(), "RotationData");
            main.postDelayed(bootTimeout, 30000);
            view.loadUrl(ORIGIN + "index.html");
        } catch (Exception | LinkageError e) {
            failed("无法初始化本地计算组件。\n" + msg(e));
        }
    }
    boolean available() { return ready && !closed; }
    boolean busy() { return callback != null; }

    void submit(JSONObject request, Consumer<Object> done) {
        if (!available()) throw new IllegalStateException("计算组件尚未就绪。");
        if (busy()) throw new IllegalStateException("请等上次操作完成。");
        String raw = request.toString();
        if (raw == null || raw.length() > PrivateFiles.LIMIT) throw new IllegalArgumentException("请求过大，请精简后重试。");
        input = raw;
        output = new StringBuilder(4096);
        callback = done;
        int id = ++ticket;
        main.postDelayed(timeout, 15 * 60 * 1000L);
        adapter.evaluateJavascript("window.compute(" + id + ")", null);
    }
    void cancel() {
        ++ticket;
        main.removeCallbacks(timeout);
        callback = null;
        input = null;
        output = null;
        if (engine != null) engine.cancel();
    }
    private void failed(String message) {
        if (closed) return;
        main.removeCallbacks(timeout);
        main.removeCallbacks(bootTimeout);
        callback = null;
        input = null;
        output = null;
        if (fault != null) fault.accept(message);
    }
    void close() {
        closed = true;
        ready = false;
        main.removeCallbacksAndMessages(null);
        cancel();
        if (engine != null) engine.close();
        if (adapter != null) {
            adapter.removeJavascriptInterface("BattleNative");
            adapter.removeJavascriptInterface("RotationData");
            adapter.destroy();
        }
        adapter = null;
        engine = null;
    }
    public final class Sink {
        @JavascriptInterface public void ready(boolean ok) {
            main.post(() -> {
                if (closed || ready) return;
                main.removeCallbacks(bootTimeout);
                if (!ok) { failed("本机计算脚本加载失败。请检查系统 WebView 版本和安装包。"); return; }
                ready = true;
                loaded.run();
            });
        }
        @JavascriptInterface public int limit() { return maxChars; }
        @JavascriptInterface public void progress(int id, String message) {
            main.post(() -> { if (id == ticket && busy()) progress.accept(message); });
        }
        @JavascriptInterface public String read(int id, int offset, int count) {
            String raw = input;
            if (raw == null || id != ticket || count != 65536 || offset < 0 || offset > raw.length()) return null;
            int end = Math.min(raw.length(), offset + count);
            if (end < raw.length() && Character.isHighSurrogate(raw.charAt(end-1))) end--;
            return raw.substring(offset, end);
        }
        @JavascriptInterface public boolean append(int id, String value) {
            StringBuilder buffer = output;
            if (buffer == null || id != ticket) return false;
            if (value == null || value.length() > 65536 || value.length() + buffer.length() > maxChars) {
                main.post(() -> { if (id == ticket) failed("结果超过本机内存预算，请缩短排轴。"); });
                return false;
            }
            buffer.append(value);
            return true;
        }
        @JavascriptInterface public void finish(int id, String reason) {
            StringBuilder buffer = output;
            if (buffer == null || id != ticket) return;
            try {
                if (reason != null && !reason.isEmpty()) throw new IllegalArgumentException(reason);
                Object value = parse(buffer.toString());
                main.post(() -> {
                    if (closed || id != ticket || callback == null) return;
                    main.removeCallbacks(timeout);
                    Consumer<Object> done = callback;
                    callback = null;
                    input = null;
                    output = null;
                    try { done.accept(value); }
                    catch (RuntimeException e) { failed(msg(e)); }
                });
            } catch (Exception | OutOfMemoryError e) {
                String message = e instanceof OutOfMemoryError ? "内存不足，请缩短时长或关闭曲线。" : msg(e);
                main.post(() -> { if (id == ticket) failed(message); });
            }
        }
    }
}
