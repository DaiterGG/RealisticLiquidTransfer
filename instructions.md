this is rules of how liquid simulation should work

every drop should collide with every wall it drop touches it

every drop is simulated at all times

moving off screen liquid should be deleted

moving container should not apply significant speed to the drops inside and drops should not phase through the wall

if container is big enough, drop entering it should be merged with other drops for optimization. similar leaving they will split back to small drops

one container should be able to move inside another container if it can fit through the opening line.
this mean that only one container (bigger) at a time can have other (smaller) inside itself.

liquid inside bigger container should collide with smaller container and enter small container

liquid inside smaller container should not be affected by bigger container around it, unless it leaves small container into bigger one

