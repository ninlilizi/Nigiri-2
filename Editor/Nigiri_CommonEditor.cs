/// <summary>
/// NKLI     : Nigiri - Editor utility
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace NKLI.Nigiri
{
#if UNITY_EDITOR
    public class Nigiri_CommonEditor : Editor
    {
        public static Texture HeaderLogo;
        public static GUIStyle contentStyle;
        public static GUIStyle titleBoxStyle;
        public static GUIStyle error;
        public override void OnInspectorGUI()
        {

            contentStyle = (GUIStyle)"TE BoxBackground";
            titleBoxStyle = (GUIStyle)"LODBlackBox";
            error = (GUIStyle)"PreButtonRed";

            HeaderLogo = Resources.Load("UI/Nigiri-Inspector-Header") as Texture;
            if (HeaderLogo == null) Debug.LogError("Failed to load Inspector image");

        }



        public static void CreateGradient(Gradient toThis = null)
        {
            GradientColorKey[] colorKey;
            GradientAlphaKey[] alphaKey;
            // Populate the color keys at the relative time 0 and 1 (0 and 100%)
            colorKey = new GradientColorKey[5];
            colorKey[0].color = new Color(70.0f / 255.0f, 135.0f / 255.0f, 213.0f / 255.0f);
            colorKey[0].time = 0.0f;
            colorKey[1].color = new Color(235.0f / 255.0f, 70.0f / 255.0f, 121.0f / 255.0f);
            colorKey[1].time = 0.25f;
            colorKey[2].color = new Color(235.0f / 255.0f, 178.0f / 255.0f, 70.0f / 255.0f);
            colorKey[2].time = 0.50f;
            colorKey[3].color = new Color(70.0f / 255.0f, 235.0f / 255.0f, 70.0f / 255.0f);
            colorKey[3].time = 0.75f;
            colorKey[4].color = new Color(70.0f / 255.0f, 213.0f / 255.0f, 235.0f / 255.0f);
            colorKey[4].time = 1.0f;

            // Populate the alpha  keys at relative time 0 and 1  (0 and 100%)
            alphaKey = new GradientAlphaKey[1];
            alphaKey[0].alpha = 1.0f;
            alphaKey[0].time = 0.0f;


            toThis.SetKeys(colorKey, alphaKey);

        }

        public static void DrawUILine(Color color, int thickness = 2, int padding = 10)
        {
            Rect r = EditorGUILayout.GetControlRect(GUILayout.Height(padding + thickness));
            r.height = thickness;
            r.y += padding / 2;
            r.x -= 2;
            r.width += 6;
            EditorGUI.DrawRect(r, color);
        }

        public static void DrawPreview(RenderTexture texture)
        {
            Rect r = EditorGUILayout.GetControlRect(GUILayout.Height(200));
            GUI.DrawTexture(r, texture, ScaleMode.ScaleToFit, false);


        }
        public static void DrawPreview(RenderTexture texture, RenderTexture texture2)
        {
            Rect r = EditorGUILayout.GetControlRect(GUILayout.Height(200));
            r.width /= 2;
            GUI.DrawTexture(r, texture2, ScaleMode.ScaleAndCrop, false);
            r.x += r.width;
            //r.xMin += r.width;
            GUI.DrawTexture(r, texture, ScaleMode.ScaleAndCrop, false);

        }



        public static void NigiriLogo()
        {
            EditorGUILayout.Space();
            Rect headerRect = GUILayoutUtility.GetLastRect();
            GUI.DrawTexture(new Rect(headerRect.x - 8, headerRect.y + 8, 188, 48), HeaderLogo, ScaleMode.ScaleToFit, true, 0.0F);
            EditorGUI.LabelField(new Rect(headerRect.x + 188, headerRect.y + 38, 128, 16), "Alpha");

            EditorGUILayout.Space();
            EditorGUILayout.Space();
            EditorGUILayout.Space();
            EditorGUILayout.Space();
            EditorGUILayout.Space();
            EditorGUILayout.Space();
            EditorGUILayout.Space();
            EditorGUILayout.Space();
            EditorGUILayout.Space();
        }

    #region TextStyles
        protected virtual GUIStyle TextTitleStyle
        {

            get
            {

                GUIStyle style = new GUIStyle(EditorStyles.label);
                style.fontStyle = FontStyle.Bold;
                style.fontSize = 20;

                return style;
            }
        }


        protected virtual GUIStyle TextSectionStyle
        {

            get
            {

                GUIStyle style = new GUIStyle(EditorStyles.label);
                style.fontStyle = FontStyle.Bold;
                style.fontSize = 10;

                return style;
            }
        }
    #endregion
    #region Separator

        public static void Separator(int height)
        {
            GUILayout.Box("", new GUILayoutOption[] { GUILayout.ExpandWidth(true), GUILayout.Height(height) });
        }


        public static void Separator(int height, Color color)
        {
            GUI.color = color;
            GUILayout.Box("", new GUILayoutOption[] { GUILayout.ExpandWidth(true), GUILayout.Height(height) });
            GUI.color = Color.white;
        }

    #endregion

    #region Fields

        public static void PropertyField(SerializedProperty property, string name, int width)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(name, GUILayout.MinWidth(20));
            EditorGUILayout.PropertyField(property, new GUIContent(""), GUILayout.MaxWidth(width), GUILayout.MinWidth(width * 0.5f));
            EditorGUILayout.EndHorizontal();
        }


        public static void CurveField(string name, SerializedProperty curve, Color color, Rect rect, int width)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(name, GUILayout.MinWidth(20));
            EditorGUILayout.CurveField(curve.animationCurveValue, color, rect, GUILayout.MaxWidth(width), GUILayout.MinWidth(width * 0.5f));
            EditorGUILayout.EndHorizontal();
        }

    #endregion

    #region Label

        public static void Label(string text, GUIStyle textStyle, bool center)
        {

            if (center)
            {

                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.Label(text, textStyle);
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label(text, textStyle);
            }
        }

        public static void Label(string text, GUIStyle textStyle, bool center, int width)
        {

            if (center)
            {

                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.Label(text, textStyle, GUILayout.Width(width));
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label(text, textStyle, GUILayout.Width(width));
            }
        }

    #endregion
    #region Header

        public static void SpaceBTHeader(string text, GUIStyle texStyle, int newHeight, Font newFont, Color color)
        {

            //GUIStyleState ss = new GUIStyleState() { textColor = color };
            GUIStyle h = new GUIStyle("Label")
            {
                font = newFont,
                fontSize = 20,

                alignment = TextAnchor.MiddleLeft,
                //border = new RectOffset(15, 7, 4, 4),
                fixedHeight = newHeight,
                //contentOffset = new Vector2(20f, -2f)
            };
            h.normal.textColor = color;


            EditorGUILayout.BeginHorizontal(h, GUILayout.Height(25));
            {

                Label(text, h, false);
            }
            EditorGUILayout.EndHorizontal();
        }

        public static void NigiriHeader(string text, GUIStyle texStyle)
        {


            GUIStyle h = new GUIStyle("ShurikenModuleTitle")
            {
                font = new GUIStyle("Label").font,
                border = new RectOffset(15, 7, 4, 4),
                fixedHeight = 30,
                contentOffset = new Vector2(20f, -2f)
            };



            EditorGUILayout.BeginHorizontal(h, GUILayout.Height(25));
            {
                Label(text, texStyle, true);
            }
            EditorGUILayout.EndHorizontal();
        }


        public static void NigiriHeader(string text, GUIStyle texStyle, int height)
        {

            GUIStyle h = new GUIStyle("ShurikenModuleTitle")
            {
                font = new GUIStyle("Label").font,
                border = new RectOffset(15, 7, 4, 4),
                fixedHeight = height,
                contentOffset = new Vector2(20f, -2f)
            };

            EditorGUILayout.BeginHorizontal(h, GUILayout.Height(25));
            {
                Label(text, texStyle, true);
            }
            EditorGUILayout.EndHorizontal();
        }


        public static void NigiriHeader(string text, GUIStyle texStyle, Color color)
        {


            GUIStyle h = new GUIStyle("ShurikenModuleTitle")
            {
                font = new GUIStyle("Label").font,
                border = new RectOffset(15, 7, 4, 4),
                fixedHeight = 30,
                contentOffset = new Vector2(20f, -2f)
            };

            GUI.backgroundColor = color;
            EditorGUILayout.BeginHorizontal(h, GUILayout.Height(25));
            GUI.backgroundColor = Color.white;
            {
                Label(text, texStyle, true);
            }
            EditorGUILayout.EndHorizontal();
        }


        public static void NigiriHeader(string text, GUIStyle texStyle, Color color, int height)
        {

            GUIStyle h = new GUIStyle("ShurikenModuleTitle")
            {
                font = new GUIStyle("Label").font,
                border = new RectOffset(15, 7, 4, 4),
                fixedHeight = height,
                contentOffset = new Vector2(20f, -2f)
            };

            GUI.backgroundColor = color;
            EditorGUILayout.BeginHorizontal(h, GUILayout.Height(25));
            GUI.backgroundColor = Color.white;
            {
                Label(text, texStyle, true);
            }
            EditorGUILayout.EndHorizontal();
        }

    #endregion

    #region Foldout Header

        public static void NigiriFoldoutHeader(string text, GUIStyle texStyle, SerializedProperty foldout)
        {

            GUIStyle h = new GUIStyle("ShurikenModuleTitle")
            {
                font = new GUIStyle("Label").font,
                border = new RectOffset(15, 7, 4, 4),
                fixedHeight = 22,
                contentOffset = new Vector2(20f, -2f)
            };

            EditorGUILayout.BeginHorizontal(h, GUILayout.Height(25));
            {

                foldout.boolValue = GUILayout.Toggle(foldout.boolValue, new GUIContent(text), EditorStyles.foldout, GUILayout.Width(25));
                //Label (tex, texStyle, true);
            }
            EditorGUILayout.EndHorizontal();
        }

        public static void NigiriFoldoutHeader(string text, GUIStyle texStyle, Color color, SerializedProperty foldout)
        {

            GUIStyle h = new GUIStyle("ShurikenModuleTitle")
            {
                font = new GUIStyle("Label").font,
                border = new RectOffset(15, 7, 4, 4),
                fixedHeight = 22,
                contentOffset = new Vector2(20f, -2f)
            };

            GUI.backgroundColor = color;
            EditorGUILayout.BeginHorizontal(h, GUILayout.Height(25));
            GUI.backgroundColor = Color.white;
            {
                foldout.boolValue = GUILayout.Toggle(foldout.boolValue, new GUIContent(text), EditorStyles.foldout, GUILayout.Width(25));
                //Label (tex, texStyle, true);
            }
            EditorGUILayout.EndHorizontal();
        }





        public static void NigiriFoldoutHeader(string text, GUIStyle texStyle, ref bool foldout)
        {

            GUIStyle h = new GUIStyle("ShurikenModuleTitle")
            {
                font = new GUIStyle("Label").font,
                border = new RectOffset(15, 7, 4, 4),
                fixedHeight = 22,
                contentOffset = new Vector2(20f, -2f)
            };

            EditorGUILayout.BeginHorizontal(h, GUILayout.Height(25));
            {
                foldout = GUILayout.Toggle(foldout, new GUIContent(text), EditorStyles.foldout, GUILayout.Width(25));
                //Label (tex, texStyle, true);
            }
            EditorGUILayout.EndHorizontal();
        }

        public static void NigiriFoldoutHeader(string text, GUIStyle texStyle, Color color, ref bool foldout)
        {

            GUIStyle h = new GUIStyle("ShurikenModuleTitle")
            {
                font = new GUIStyle("Label").font,
                border = new RectOffset(15, 7, 4, 4),
                fixedHeight = 22,
                contentOffset = new Vector2(20f, -2f)
            };

            GUI.backgroundColor = color;
            EditorGUILayout.BeginHorizontal(h, GUILayout.Height(25));
            GUI.backgroundColor = Color.white;
            {
                foldout = GUILayout.Toggle(foldout, new GUIContent(text), EditorStyles.foldout, GUILayout.Width(25));
                //Label (tex, texStyle, true);
            }
            EditorGUILayout.EndHorizontal();
        }


        public static void NigiriLabeledSlider(SerializedProperty property, GUIContent lable, string minLabel, string maxLabel)
        {
            GUIStyle h = new GUIStyle(GUI.skin.label);


            Rect position = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            EditorGUILayout.BeginHorizontal(h, GUILayout.Height(50));

            // Draw label
            position = EditorGUI.PrefixLabel(position, lable);
            // EditorGUI.indentLevel--;

            // Draw slider
            EditorGUILayout.PropertyField(property, new GUIContent(" Amount of traces to clear screen"));
            //property.floatValue = EditorGUI.Slider(position, property.floatValue, 0f, 1f);
            float labelWidth = position.width;

            // Move to next line
            position.y += EditorGUIUtility.singleLineHeight;
            position.y += EditorGUIUtility.singleLineHeight;
            position.y += EditorGUIUtility.singleLineHeight;

            // Subtract the text field width thats drawn with slider
            position.width -= EditorGUIUtility.fieldWidth;
            // TextAnchor defaultAlignment = GUI.skin.label.alignment;
            h.alignment = TextAnchor.UpperLeft; EditorGUI.LabelField(position, minLabel, h);
            h.alignment = TextAnchor.UpperRight; EditorGUI.LabelField(position, maxLabel, h);
            // GUI.skin.label.alignment = defaultAlignment;
            EditorGUILayout.EndHorizontal();

        }

    #endregion

    #region Progress Bar

        public static void ProgressBar(float value, string name, bool showPorcentage)
        {

            EditorGUI.ProgressBar(GUILayoutUtility.GetRect(0, 20), value / 100, showPorcentage ? name + value + "%" : name);
        }

        public static void ProgressBar(Rect rect, float value, string name, bool showPorcentage)
        {

            EditorGUI.ProgressBar(rect, value / 100f, showPorcentage ? name + value + "%" : name);
        }
    #endregion

    }
#endif
}
