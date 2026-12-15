using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;

[CustomPropertyDrawer(typeof(InputEvent))]
public class InputEventEditor : PropertyDrawer
{
    private static readonly InputActionMap[] _maps = InputSystem.actions.actionMaps.ToArray();
    private string[] _mapOptions = _maps.Select(a => a.name).ToArray();
    private string[] _actionOptions;

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        property.serializedObject.Update();

        var mapIndexProp = property.FindPropertyRelative("_mapIndex");
        var actionIndexProp = property.FindPropertyRelative("_actionIndex");
        var inputTypeProp = property.FindPropertyRelative("_inputType");

        if(EditorGUILayout.Popup("カテゴリ", mapIndexProp.intValue, _mapOptions) is var newMapI && newMapI != mapIndexProp.intValue)
        {
            mapIndexProp.intValue = newMapI;
        }

        _actionOptions = _maps[mapIndexProp.intValue].Select(a => a.name).ToArray();

        if(EditorGUILayout.Popup("アクション", Math.Min(actionIndexProp.intValue, _actionOptions.Length - 1), _actionOptions) is var newActionI && newActionI != actionIndexProp.intValue)
        {
            actionIndexProp.intValue = newActionI;
            property.FindPropertyRelative("_action").boxedValue = _maps[mapIndexProp.intValue].ToArray()[newActionI].Clone();
        }

        EditorGUILayout.PropertyField(inputTypeProp, new GUIContent("受付形式"));
        EditorGUILayout.PropertyField(property.FindPropertyRelative("_inputEvent"));

        EditorGUI.LabelField(position, new GUIContent($"{_mapOptions[mapIndexProp.intValue]}/{_actionOptions[actionIndexProp.intValue]}/{inputTypeProp.GetEnumName<InputType>()}"));

        property.serializedObject.ApplyModifiedProperties();
    }
}
