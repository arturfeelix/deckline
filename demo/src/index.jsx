import { registerRoot, Composition } from 'remotion';
import { Demo, FRAMES, FPS } from './Demo';

const Root = () => (
  <>
    <Composition id="Demo" component={Demo} durationInFrames={FRAMES} fps={FPS} width={1280} height={720} />
  </>
);

registerRoot(Root);
