using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Added to pooled effects so the pool can keep track of each one's pending return.
/// </summary>
public class Poolable : MonoBehaviour
{
    /// <summary>
    /// The timer that will send this object back to the pool, if one is running. Kept so that an object
    /// re-spawned before its timer runs out can have the old timer cancelled — otherwise it would be
    /// pulled back out from under its new use.
    /// </summary>
    public Coroutine returnCoroutine;
}
