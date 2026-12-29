package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;
import org.json.JSONTokener;

import java.io.FilterInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.nio.charset.CharacterCodingException;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Collections;
import java.util.Iterator;
import java.util.List;
import java.util.Locale;

/** JSON remains the desktop's data model. Edits always start from a deep copy. */
final class J {
    private J() {}

    static JSONObject obj(Object... pairs) {
        JSONObject result = new JSONObject();
        for (int i = 0; i < pairs.length; i += 2) put(result, (String) pairs[i], pairs[i+1]);
        return result;
    }
    static JSONArray arr(Object... values) {
        JSONArray result = new JSONArray();
        for (Object value : values) result.put(value);
        return result;
    }
    static void put(JSONObject object, String key, Object value) {
        try { object.put(key, value); } catch (JSONException e) { throw new IllegalArgumentException(e.getMessage()); }
    }
    static void set(JSONArray array, int index, Object value) {
        try { array.put(index, value); } catch (JSONException e) { throw new IllegalArgumentException(e.getMessage()); }
    }
    static JSONObject o(JSONObject object, String key) {
        JSONObject child = object == null ? null : object.optJSONObject(key);
        return child == null ? obj() : child;
    }
    static JSONArray a(JSONObject object, String key) {
        JSONArray child = object == null ? null : object.optJSONArray(key);
        return child == null ? arr() : child;
    }
    static JSONObject at(JSONArray list, int i) {
        JSONObject child = list == null ? null : list.optJSONObject(i);
        return child == null ? obj() : child;
    }
    static JSONArray row(JSONArray list, int i) {
        JSONArray child = list == null ? null : list.optJSONArray(i);
        return child == null ? arr() : child;
    }
    static String str(JSONObject json, String key, String fallback) {
        return json == null || json.isNull(key) ? fallback : json.optString(key, fallback);
    }
    static String str(JSONArray json, int index) {
        return json == null || json.isNull(index) ? "" : json.optString(index, "");
    }
    static List<String> keys(JSONObject object) {
        List<String> keys = new ArrayList<>();
        if (object != null) {
            Iterator<String> iterator = object.keys();
            while (iterator.hasNext()) keys.add(iterator.next());
        }
        return keys;
    }
    static List<String> strings(JSONArray values) {
        List<String> result = new ArrayList<>();
        for (int i=0; i<values.length(); i++) result.add(str(values, i));
        return result;
    }
    static void overlay(JSONObject dest, JSONObject src) {
        for (String k : keys(src)) put(dest, k, src.opt(k));
    }
    static JSONObject cloneObj(JSONObject value) {
        try { return new JSONObject(value.toString()); }
        catch (JSONException e) { throw new IllegalArgumentException("无法复制方案。"); }
    }
    static Object parse(String raw) {
        if (raw == null || raw.isEmpty()) throw new IllegalArgumentException("文件为空。");
        try {
            JSONTokener t = new JSONTokener(raw.startsWith("\uFEFF") ? raw.substring(1) : raw);
            Object value = t.nextValue();
            if (t.nextClean() != 0) throw new JSONException("多余内容");
            return value;
        } catch (JSONException | StackOverflowError e) {
            throw new IllegalArgumentException("文件格式不正确，请选择完整的 JSON 文件。");
        }
    }
    static JSONObject parseObject(String raw) {
        Object value = parse(raw);
        if (!(value instanceof JSONObject)) throw new IllegalArgumentException("这里需要 JSON 对象。");
        return (JSONObject) value;
    }
    static String pretty(Object value) {
        try {
            if (value instanceof JSONObject) return ((JSONObject) value).toString(2);
            if (value instanceof JSONArray) return ((JSONArray) value).toString(2);
        } catch (JSONException ignored) {}
        return String.valueOf(value);
    }
    static String readUtf8(InputStream input, int limit) throws IOException {
        if (input == null) throw new IOException("无法打开所选文件。");
        InputStream bounded = new FilterInputStream(input) {
            int remaining = limit;
            private void count(int n) throws IOException {
                if (n > remaining) throw new IOException("文件过大，请拆分后重试。");
                if (n > 0) remaining -= n;
            }
            @Override public int read() throws IOException {
                int value = super.read();
                if (value >= 0) count(1);
                return value;
            }
            @Override public int read(byte[] buffer, int offset, int length) throws IOException {
                int n = super.read(buffer, offset, length);
                count(n);
                return n;
            }
        };
        try {
            InputStreamReader reader = new InputStreamReader(bounded, StandardCharsets.UTF_8.newDecoder());
            StringBuilder output = new StringBuilder();
            char[] buffer = new char[8192];
            for (int n; (n = reader.read(buffer)) != -1; ) output.append(buffer, 0, n);
            return output.toString();
        } catch (CharacterCodingException e) {
            throw new IOException("文件含有无效的 UTF-8 字符。请检查文件是否完整，或另存为 UTF-8 后重试。");
        }
    }
    static byte[] encodeUtf8(String text) throws IOException {
        for (int i = 0; i < text.length(); i++) {
            char c = text.charAt(i);
            if (!Character.isSurrogate(c)) continue;
            if (i + 1 >= text.length() || !Character.isSurrogatePair(c, text.charAt(++i)))
                throw new IOException("内容含有不完整的字符，无法保存为 UTF-8。");
        }
        return text.getBytes(StandardCharsets.UTF_8);
    }
    static String num(double value) {
        if (!Double.isFinite(value)) return "—";
        if (value == (long) value) return Long.toString((long)value);
        return String.format(Locale.ROOT, "%.2f", value).replaceAll("0+$", "").replaceAll("\\.$", "");
    }
    static String compact(double value) {
        return Math.abs(value) >= 10000 ? num(value / 10000) + " 万" : num(value);
    }
    static String rounded(double value) {
        return String.format(Locale.ROOT, "%,.0f", value);
    }
    static String seconds(int frame) { return num(frame / 60d) + " 秒"; }
    static int clamp(int n, int lo, int hi) { return Math.max(lo, Math.min(hi, n)); }
    static String msg(Throwable error) {
        String text = error.getMessage();
        if (text == null || text.isEmpty()) return "本次操作未完成。";
        return text.length() < 2200 ? text : text.substring(0, 2200) + "…";
    }
}
