package cn.rotationlab.mobile;

import android.text.SpannableStringBuilder;
import android.text.Spanned;
import android.text.style.ForegroundColorSpan;
import android.view.View;
import android.view.ViewGroup;
import android.widget.TextView;
import java.util.Locale;
import org.json.JSONArray;
import org.json.JSONObject;

/** Actor colours are independent of the attack's damage type and any reaction. */
final class Elements {
    private Elements() {}

    static int ink(String element) {
        switch (element == null ? "" : element.trim().toLowerCase(Locale.ROOT)) {
            case "pyro": case "火": case "火元素": return 0xffb23c24;
            case "hydro": case "水": case "水元素": return 0xff155aa9;
            case "electro": case "雷": case "雷元素": return 0xff7941a3;
            case "cryo": case "冰": case "冰元素": return 0xff096879;
            case "dendro": case "草": case "草元素": return 0xff486918;
            case "anemo": case "风": case "风元素": return 0xff007052;
            case "geo": case "岩": case "岩元素": return 0xff86530e;
            default: return 0xff40515a;
        }
    }

    /** Apply a named span even after a thumbnail or badge has been prepended. */
    static void tone(View view, String name, String element) {
        if (name == null || name.isEmpty()) return;
        if (view instanceof TextView) {
            TextView label = (TextView)view;
            CharSequence before = label.getText();
            CharSequence after = tint(before, name, element);
            if (after != before) label.setText(after);
        } else if (view instanceof ViewGroup) {
            ViewGroup row = (ViewGroup)view;
            for (int i = 0; i < row.getChildCount(); i++) tone(row.getChildAt(i), name, element);
        }
    }

    static void team(View row, Lab lab, JSONArray members) {
        for (int i = 0; i < members.length(); i++) {
            JSONObject actor = members.optJSONObject(i);
            if (actor != null) tone(row, lab.name(actor), lab.actorElement(actor));
        }
    }

    static void amount(View view, String value, String element) {
        if (view instanceof TextView) {
            TextView label = (TextView)view;
            if (value.contentEquals(label.getText())) label.setTextColor(ink(element));
        } else if (view instanceof ViewGroup) {
            ViewGroup row = (ViewGroup)view;
            for (int i=0; i<row.getChildCount(); i++) amount(row.getChildAt(i), value, element);
        }
    }

    static CharSequence tint(CharSequence text, String name, String element) {
        if (text == null || name == null || name.isEmpty()) return text;
        int from = text.toString().indexOf(name);
        if (from < 0) return text;
        SpannableStringBuilder result = new SpannableStringBuilder(text);
        result.setSpan(new ForegroundColorSpan(ink(element)), from, from + name.length(),
                Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
        return result;
    }
}
