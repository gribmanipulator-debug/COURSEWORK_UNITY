// Статичний реєстр - щоб можна було знаходити об'єкти з інших сцен за ID
// Об'єкти самі себе туди записують/видаляють при вмиканні/вимиканні
using System.Collections.Generic;
using UnityEngine;

public static class PortalRegistry
{
    private static readonly Dictionary<string, Transform> anchors = new();

    public static void Register(string id, Transform anchorTransform)
    {
        anchors[id] = anchorTransform;
    }

    public static void Unregister(string id)
    {
        anchors.Remove(id);
    }

    public static Transform Get(string id)
    {
        return anchors.TryGetValue(id, out Transform result) ? result : null;
    }
}