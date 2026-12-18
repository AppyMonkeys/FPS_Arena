using UnityEngine;
using System.Collections;

[ExecuteInEditMode]
public class GotoState : MonoBehaviour {

	public string state;
	public bool refresh;

	// Use this for initialization
	void Start () {
	
	}
	
	// Update is called once per frame
	void Update () {
	
		if( refresh )
		{
			refresh = false;
			Animator[] animators = GetComponentsInChildren<Animator>();
			if( animators != null )
			{
				foreach(Animator anim in animators)
				{
					anim.Play(state);
				}
			}
		}
	}
}
