package cn.rotationlab.mobile;

import android.content.Context;
import android.content.SharedPreferences;
import android.os.Handler;
import android.os.Looper;
import android.util.AtomicFile;

import org.json.JSONObject;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.file.Files;
import java.nio.file.StandardCopyOption;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashSet;
import java.util.List;
import java.util.Set;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.function.Consumer;
import static cn.rotationlab.mobile.J.*;

/** Private atomic files. Drafts and inventory switch to independent files on read failure. */
final class PrivateFiles {
    static final int LIMIT = 16 * 1024 * 1024;
    private final ExecutorService queue = Executors.newSingleThreadExecutor();
    private final Handler ui = new Handler(Looper.getMainLooper());
    private final File directory;
    private final SharedPreferences recovery, accounts;
    // The file destinations never change while an Activity or its queued writes are alive.
    final String uid;
    private final Consumer<String> warn;
    final Store workspace, inventory;

    PrivateFiles(Context context, Consumer<String> warn) {
        this.directory = context.getFilesDir();
        this.warn = warn;
        recovery = context.getSharedPreferences("recovery", Context.MODE_PRIVATE);
        accounts = context.getSharedPreferences("rotation-accounts", Context.MODE_PRIVATE);
        String selected = accounts.getString("current", "");
        uid = Accounts.valid(selected) ? selected : "";
        String scope = uid.isEmpty() ? "" : "uid-" + uid + "-";
        workspace = new Store(scope + "workspace", scope + "latest", scope + "recovered-");
        inventory = new Store(scope + "inventory", scope + "latest-inventory", scope + "inventory-recovered-");
    }

    String account() { return Accounts.accountName(uid); }

    List<String> known() {
        Set<String> ids = new HashSet<>(accounts.getStringSet("known", Collections.emptySet()));
        ids.removeIf(id -> !Accounts.valid(id));
        if (!uid.isEmpty()) ids.add(uid);
        List<String> result = new ArrayList<>(ids);
        Collections.sort(result);
        return result;
    }

    void select(String next, Runnable done, Consumer<String> failed) {
        if (!"".equals(next) && !Accounts.valid(next)) throw new IllegalArgumentException("请核对游戏 UID。");
        queue.execute(() -> {
            try {
                Set<String> ids = new HashSet<>(known());
                if (!next.isEmpty()) ids.add(next);
                if (!accounts.edit().putString("current", next).putStringSet("known", ids).commit()) {
                    // SharedPreferences updates its process cache even if the disk commit fails.
                    accounts.edit().putString("current", uid).commit();
                    throw new IOException("未能保存当前档案，仍使用原档案。");
                }
                ui.post(done);
            } catch (Exception e) {
                ui.post(() -> failed.accept(msg(e)));
            }
        });
    }

    final class Store {
        private final String original, key, prefix;
        private String active, damaged;
        private Store(String name, String key, String prefix) {
            this.original = name;
            this.key = key;
            this.prefix = prefix;
            String current = recovery.getString(key, original);
            active = valid(current) ? current : original;
            String old = recovery.getString(key + "-damaged", null);
            if (valid(old) && !old.equals(active)) damaged = old;
        }
        private boolean valid(String name) {
            return original.equals(name) || name != null && name.matches(prefix + "[0-9]+");
        }
        private AtomicFile file(String name) {
            if (!valid(name)) throw new IllegalArgumentException("本机文件名无效。");
            return new AtomicFile(new File(directory, name + ".json"));
        }
        private boolean exists(AtomicFile file) {
            return file.getBaseFile().exists() || new File(file.getBaseFile() + ".bak").exists();
        }

        /** Validation runs on the same single writer as parsing. Never repair the original in place. */
        void read(Consumer<JSONObject> validate, Consumer<JSONObject> done, Consumer<String> failed) {
            queue.execute(() -> {
                AtomicFile source = file(active);
                try {
                    JSONObject value;
                    if (!exists(source)) value = null;
                    else try (InputStream input = source.openRead()) {
                        value = parseObject(readUtf8(input, LIMIT));
                        validate.accept(value);
                    }
                    ui.post(() -> done.accept(value));
                } catch (Exception e) {
                    damaged = active;
                    long suffix = System.currentTimeMillis();
                    do { active = prefix + suffix++; } while (exists(file(active)));
                    ui.post(() -> failed.accept(msg(e)));
                }
            });
        }
        void write(String text, Runnable done) {
            write(text, done, warn);
        }
        void write(String text, Runnable done, Consumer<String> failed) {
            queue.execute(() -> {
                AtomicFile dest = file(active);
                File staged = null;
                try {
                    byte[] data = encodeUtf8(text);
                    if (data.length > LIMIT) throw new IOException("本机文件超过 16 MiB，请先导出并精简副本。");
                    // AtomicFile reads recover older .bak files. For new writes use an
                    // explicit, checked rename: finishWrite can return after a failed
                    // rename and must not be interpreted as an acknowledged save.
                    File target = dest.getBaseFile();
                    if (new File(target + ".bak").exists()) {
                        try (InputStream previous = dest.openRead()) { /* restore a legacy backup */ }
                        if (new File(target + ".bak").exists()) throw new IOException("请先恢复旧存档。");
                    }
                    staged = File.createTempFile("rotation-", ".pending", directory);
                    try (FileOutputStream out = new FileOutputStream(staged)) {
                        out.write(data);
                        out.getFD().sync();
                    }
                    Files.move(staged.toPath(),target.toPath(),StandardCopyOption.ATOMIC_MOVE,
                            StandardCopyOption.REPLACE_EXISTING);
                    staged = null;
                    // Switch only after a successful atomic write. Keep the historic workspace key.
                    if (damaged != null && !active.equals(recovery.getString(key, null))) {
                        boolean saved = recovery.edit().putString(key, active)
                                .putString(key + "-damaged", damaged).commit();
                        if (!saved) throw new IOException("独立副本的路径尚未保存，请先导出备份。");
                    }
                    if (done != null) ui.post(done);
                } catch (Exception e) {
                    if (staged != null) staged.delete();
                    ui.post(() -> failed.accept("保存失败，已保留原文件。\n" + msg(e)));
                }
            });
        }

        boolean hasDamaged() { return damaged != null; }
        void copyDamaged(OutputStream target) throws IOException {
            if (damaged == null || damaged.equals(active)) throw new IOException("没有待修复原件。");
            try (InputStream input = file(damaged).openRead()) {
                byte[] buffer = new byte[32768];
                for (int n; (n = input.read(buffer)) != -1; ) target.write(buffer, 0, n);
            }
        }
    }
    void task(Runnable task) { queue.execute(task); }
    void close() { queue.shutdown(); }
}
